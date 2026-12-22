using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Battle
{
    public enum CombatRole
    {
        Melee,
        Ranged,
        Healer,
    }

    /// <summary>
    /// AI chiến đấu: tìm địch trong bán kính phát hiện, tiến lại, đánh khi trong tầm.
    /// Không thấy địch thì hành quân theo hướng của phe. Địch tới tường thành thì đánh tường.
    /// Ranged bắn đạn; Healer hồi máu cho đồng đội bị thương nhất.
    /// </summary>
    [RequireComponent(typeof(Unit))]
    public class BattleUnitAI : MonoBehaviour
    {
        /// <summary>Buff toàn đội theo team (vd. kỹ năng Kèn xung trận). Đặt lại về 1 khi bắt đầu trận.</summary>
        public static readonly float[] TeamDamageBuff = { 1f, 1f };
        public static readonly float[] TeamSpeedBuff = { 1f, 1f };

        public CombatRole role = CombatRole.Melee;
        public bool fighting;

        [Header("Hành quân")]
        [Tooltip("Hướng đi khi không có mục tiêu: +1 sang phải, -1 sang trái, 0 đứng yên")]
        public float marchDirection;
        [Tooltip("Đi tới x này thì dừng (chỉ áp dụng khi hành quân sang phải)")]
        public float marchLimitX = float.MaxValue;
        [Tooltip("Bán kính phát hiện địch. 0 = thấy toàn bản đồ")]
        public float aggroRadius;
        [Tooltip("Đứng yên một chỗ (vd. cung thủ trên tường)")]
        public bool stationary;
        [Tooltip("Tường thành mà unit này sẽ đánh khi tới gần (chỉ gán cho phe địch)")]
        public CastleWall wall;
        public float verticalMin = -100f, verticalMax = 100f;

        [Header("Di chuyển")]
        public float separationRadius = 0.95f;
        public float separationForce = 4f;
        [Tooltip("Thân unit chiếm thêm bao nhiêu khoảng cách khi so tầm đánh")]
        public float bodyRadius = 0.35f;
        public float speedMultiplier = 1f;

        [Header("Đánh")]
        [Range(0.1f, 0.9f)] public float hitMoment = 0.55f;
        public float retargetInterval = 0.4f;
        public float healSearchRange = 7f;
        [Tooltip("Nhân sát thương / lượng hồi")]
        public float damageMultiplier = 1f;
        public float rangeMultiplier = 1f;

        [Header("Xung phong (unit có âm thanh xung phong, vd. kỵ binh)")]
        public float chargeDistance = 2.5f;
        public float chargeDamageMultiplier = 2f;

        private Unit _unit;
        private Unit _target;
        private bool _targetIsWall;
        private float _cooldown;
        private float _retargetTimer;
        private bool _attacking;
        private bool _hitDone;
        private float _attackTimer;
        private float _attackDuration;
        private float _runDistance;
        private bool _chargeAnnounced;
        private bool _charged;
        private UnitFxEntry _fx;
        private static BattleFx Fx => BattleFx.Instance;

        public Unit Target => _target;
        private UnitStats Stats => _unit.definition.stats;
        private int Team => Mathf.Clamp(_unit.team, 0, 1);
        private float Range => Stats.attackRange * rangeMultiplier;
        private float Reach => Range + bodyRadius * 2f;
        private float Speed => Stats.moveSpeed * speedMultiplier * TeamSpeedBuff[Team];
        private int Damage => Mathf.Max(1, Mathf.RoundToInt(Stats.damage * damageMultiplier * TeamDamageBuff[Team]));

        private void Awake()
        {
            _unit = GetComponent<Unit>();
            _cooldown = Random.Range(0f, 0.5f);
        }

        private void Start() => _fx = Fx != null ? Fx.Entry(_unit) : null;

        private void Update()
        {
            if (_unit.IsDead || _unit.definition == null) return;
            if (!fighting)
            {
                _unit.Animator.Play(UnitAnimState.Idle);
                return;
            }

            if (_attacking)
            {
                UpdateAttack();
                return;
            }

            _cooldown -= Time.deltaTime;
            _retargetTimer -= Time.deltaTime;
            if (_retargetTimer <= 0f || (!_targetIsWall && (_target == null || _target.IsDead))
                || (role == CombatRole.Healer && _target != null && IsHealthy(_target)))
            {
                _retargetTimer = retargetInterval * Random.Range(0.8f, 1.2f);
                Retarget();
            }

            if (_targetIsWall)
            {
                if (wall == null || wall.Destroyed) { _targetIsWall = false; Idle(); return; }
                _unit.Animator.SetFacing(true);
                ApplySeparation(0.5f);
                _unit.Animator.Play(UnitAnimState.Idle);
                if (_cooldown <= 0f) StartAttack();
                return;
            }

            if (_target == null)
            {
                NoTarget();
                return;
            }

            Vector3 to = _target.transform.position - transform.position;
            _unit.Animator.SetFacing(to.x < 0f);

            if (to.magnitude > Reach)
            {
                if (stationary || (role == CombatRole.Ranged && !CanChase())) { NoTarget(); return; }
                MoveTowards(_target.transform.position);
            }
            else
            {
                ApplySeparation(0.5f);
                _unit.Animator.Play(UnitAnimState.Idle);
                if (_cooldown <= 0f) StartAttack();
            }

            // Xung phong: chạy đủ xa về phía địch thì hô xung phong, đòn kế tiếp mạnh hơn
            if (_fx != null && _fx.CanCharge && role == CombatRole.Melee && !_chargeAnnounced
                && _runDistance >= chargeDistance && to.magnitude > Reach)
            {
                _chargeAnnounced = true;
                Fx.OnChargeStart(_unit);
            }
        }

        /// <summary>Lính đánh xa chỉ tiến lại gần mục tiêu khi không có hướng hành quân (chế độ đấu tự do).</summary>
        private bool CanChase() => Mathf.Approximately(marchDirection, 0f);

        private void Retarget()
        {
            _targetIsWall = false;
            if (role == CombatRole.Healer)
            {
                _target = FindHealTarget();
                return;
            }

            float search = aggroRadius > 0f ? Mathf.Max(aggroRadius, Reach) : float.MaxValue;
            if (stationary) search = Reach;
            _target = FindNearestEnemy(search);

            // Địch tới tường: cận chiến đánh tường ngay; đánh xa vẫn ưu tiên lính trong tầm
            if (wall != null && !wall.Destroyed && transform.position.x - wall.FrontX <= Reach)
            {
                if (role == CombatRole.Melee || _target == null || (_target.transform.position - transform.position).magnitude > Reach)
                {
                    _target = null;
                    _targetIsWall = true;
                }
            }
        }

        private void NoTarget()
        {
            if (role == CombatRole.Healer)
            {
                var buddy = FindNearestAlly();
                if (buddy != null && !stationary && Vector2.Distance(buddy.transform.position, transform.position) > 2.5f)
                {
                    MoveTowards(buddy.transform.position);
                    return;
                }
                if (buddy != null) { Idle(); return; }
            }

            if (stationary || Mathf.Approximately(marchDirection, 0f)) { Idle(); return; }
            if (marchDirection > 0f && transform.position.x >= marchLimitX) { Idle(); return; }
            MoveTowards(transform.position + new Vector3(marchDirection * 5f, 0f, 0f));
        }

        private void Idle()
        {
            ApplySeparation(0.5f);
            _unit.Animator.Play(UnitAnimState.Idle);
        }

        private void StartAttack()
        {
            _attacking = true;
            _hitDone = false;
            _attackTimer = 0f;
            _unit.Animator.Play(UnitAnimState.Attack, true);
            _charged = !_targetIsWall && _fx != null && _fx.CanCharge && _runDistance >= chargeDistance;
            _runDistance = 0f;
            _chargeAnnounced = false;
            if (Fx != null) Fx.OnAttackStart(_unit);
            _attackDuration = Mathf.Max(0.3f, _unit.Animator.CurrentClipDuration);
            _cooldown = Mathf.Max(Stats.attackCooldown, _attackDuration) + Random.Range(0f, 0.2f);
        }

        private void UpdateAttack()
        {
            _attackTimer += Time.deltaTime;
            if (!_hitDone && _attackTimer >= _attackDuration * hitMoment)
            {
                _hitDone = true;
                DoHit();
            }
            if (_attackTimer >= _attackDuration)
            {
                _attacking = false;
                _unit.Animator.Play(UnitAnimState.Idle, true);
            }
        }

        private void DoHit()
        {
            if (_targetIsWall)
            {
                if (wall == null || wall.Destroyed) return;
                if (role != CombatRole.Melee && Fx != null) Fx.OnRelease(_unit);
                if (Fx != null) Fx.OnWallHit(_unit, wall.HitPoint(transform.position.y));
                wall.TakeDamage(Damage);
                return;
            }

            if (_target == null || _target.IsDead) return;
            switch (role)
            {
                case CombatRole.Healer:
                    if (Fx != null)
                    {
                        Fx.OnRelease(_unit);
                        Fx.OnHeal(_unit, _target);
                    }
                    _target.Heal(Damage);
                    break;

                case CombatRole.Ranged:
                    if (Fx != null) Fx.OnRelease(_unit);
                    var from = transform.position + new Vector3(_unit.Animator.FacingLeft ? -0.35f : 0.35f, 0.75f, 0f);
                    if (_fx != null && _fx.projectile.IsValid)
                    {
                        var fx = _fx;
                        bool facingLeft = _unit.Animator.FacingLeft;
                        Projectile.Spawn(from, _target, _unit.team, Damage, fx.projectile,
                            (hit, pos) => { if (BattleFx.Instance != null) BattleFx.Instance.OnProjectileImpact(fx, hit, pos, facingLeft); });
                    }
                    else
                    {
                        if (Fx != null) Fx.OnMeleeHit(_unit, _target, false);
                        _target.TakeDamage(Damage);
                    }
                    break;

                default:
                    int dmg = _charged ? Mathf.RoundToInt(Damage * chargeDamageMultiplier) : Damage;
                    if (Fx != null) Fx.OnMeleeHit(_unit, _target, _charged);
                    _charged = false;
                    _target.TakeDamage(dmg);
                    break;
            }
        }

        private void MoveTowards(Vector3 destination)
        {
            if (stationary) { Idle(); return; }
            Vector3 dir = destination - transform.position;
            dir.z = 0f;
            if (dir.sqrMagnitude > 1e-4f) dir.Normalize();
            float step = Speed * Time.deltaTime;
            transform.position += dir * step;
            _runDistance += step;
            ApplySeparation(1f);
            _unit.Animator.SetFacing(dir.x < 0f);
            _unit.Animator.Play(UnitAnimState.Walk);
        }

        /// <summary>Đẩy nhẹ các unit đứng chồng lên nhau ra xa, giữ trong sân và không lọt qua tường.</summary>
        private void ApplySeparation(float weight)
        {
            if (stationary) return;
            Vector3 push = Vector3.zero;
            Vector3 p = transform.position;
            float r2 = separationRadius * separationRadius;
            var all = Unit.AllAlive;
            for (int i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == _unit) continue;
                Vector3 d = p - other.transform.position;
                d.z = 0f;
                float sq = d.sqrMagnitude;
                if (sq >= r2) continue;
                float dist = Mathf.Sqrt(sq);
                if (dist < 1e-3f) d = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f);
                push += d.normalized * (separationRadius - dist) / separationRadius;
            }
            p += push * (separationForce * weight * Time.deltaTime);
            p.y = Mathf.Clamp(p.y, verticalMin, verticalMax);
            if (wall != null && !wall.Destroyed) p.x = Mathf.Max(p.x, wall.FrontX + bodyRadius);
            transform.position = p;
        }

        private Unit FindNearestEnemy(float maxDistance)
        {
            Unit best = null;
            float bestSq = maxDistance >= float.MaxValue ? float.MaxValue : maxDistance * maxDistance;
            var all = Unit.AllAlive;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (u.team == _unit.team || u.IsDead) continue;
                float sq = (u.transform.position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = u; }
            }
            return best;
        }

        private Unit FindNearestAlly()
        {
            Unit best = null;
            float bestSq = float.MaxValue;
            foreach (var u in Unit.AllAlive)
            {
                if (u == _unit || u.team != _unit.team || u.IsDead) continue;
                if (u.TryGetComponent(out BattleUnitAI ai) && (ai.role == CombatRole.Healer || ai.stationary)) continue;
                float sq = (u.transform.position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = u; }
            }
            return best;
        }

        private Unit FindHealTarget()
        {
            Unit best = null;
            float bestPct = 1f;
            foreach (var u in Unit.AllAlive)
            {
                if (u.team != _unit.team || u.IsDead || IsHealthy(u)) continue;
                if ((u.transform.position - transform.position).magnitude > healSearchRange) continue;
                float pct = (float)u.CurrentHealth / u.MaxHealth;
                if (pct < bestPct) { bestPct = pct; best = u; }
            }
            return best;
        }

        private static bool IsHealthy(Unit u) => u.CurrentHealth >= u.MaxHealth;
    }
}
