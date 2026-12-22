using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Units
{
    /// <summary>Thành phần gốc của mọi prefab unit.</summary>
    [RequireComponent(typeof(UnitSpriteAnimator))]
    public class Unit : MonoBehaviour
    {
        /// <summary>Tất cả unit còn sống trong scene.</summary>
        public static readonly List<Unit> AllAlive = new List<Unit>();

        public UnitDefinition definition;
        public UnitFaction faction = UnitFaction.Alive;
        public Color teamColor = new Color(0.2f, 0.45f, 1f, 0.75f);
        [Tooltip("Đội: các unit khác team là kẻ địch")]
        public int team;

        [Header("Chết")]
        public float deathFadeTime = 0.8f;

        public int CurrentHealth { get; private set; }
        [Tooltip("Nhân máu tối đa (nâng cấp, độ khó màn, boss)")]
        public float healthMultiplier = 1f;

        public int MaxHealth => definition != null ? Mathf.Max(1, Mathf.RoundToInt(definition.stats.maxHealth * healthMultiplier)) : 1;
        public bool IsDead { get; private set; }
        public UnitSpriteAnimator Animator { get; private set; }

        public event Action<Unit> Died;
        public event Action<Unit, int> HealthChanged;

        private void Awake()
        {
            Animator = GetComponent<UnitSpriteAnimator>();
            Animator.ClipFinished += OnClipFinished;
        }

        private void OnEnable()
        {
            if (!IsDead && !AllAlive.Contains(this)) AllAlive.Add(this);
        }

        private void OnDisable() => AllAlive.Remove(this);

        private void Start()
        {
            // Nếu chưa ai gọi Setup (vd. kéo prefab thẳng vào scene) thì tự khởi tạo
            if (Animator.Skin == null) Setup(faction, teamColor);
        }

        public void Setup(UnitFaction newFaction, Color newTeamColor)
        {
            if (Animator == null) Animator = GetComponent<UnitSpriteAnimator>();
            faction = newFaction;
            teamColor = newTeamColor;
            IsDead = false;
            CurrentHealth = MaxHealth;

            if (definition != null)
            {
                Animator.artFacesLeft = definition.artFacesLeft;
                Animator.SetSkin(definition.GetSkinOrDefault(faction));
            }
            Animator.SetTeamColor(teamColor);
            Animator.Play(UnitAnimState.Idle, true);
        }

        /// <summary>Đổi hệ số máu và hồi đầy máu.</summary>
        public void SetHealthMultiplier(float multiplier)
        {
            healthMultiplier = Mathf.Max(0.01f, multiplier);
            CurrentHealth = MaxHealth;
        }

        public void Attack() => Animator.Play(UnitAnimState.Attack, true);
        public void SetMoving(bool moving) => Animator.Play(moving ? UnitAnimState.Walk : UnitAnimState.Idle);

        public void TakeDamage(int amount)
        {
            if (IsDead || amount <= 0) return;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            HealthChanged?.Invoke(this, -amount);
            if (CurrentHealth <= 0) Die();
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0) return;
            int before = CurrentHealth;
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
            if (CurrentHealth != before) HealthChanged?.Invoke(this, CurrentHealth - before);
        }

        public void Die()
        {
            if (IsDead) return;
            IsDead = true;
            CurrentHealth = 0;
            AllAlive.Remove(this);
            Died?.Invoke(this);
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            Animator.Play(UnitAnimState.Idle, true);
            Animator.enabled = false; // đứng hình
            var renderers = GetComponentsInChildren<SpriteRenderer>();
            var startColors = new Color[renderers.Length];
            Vector3 baseScale = transform.localScale;
            for (int i = 0; i < renderers.Length; i++) startColors[i] = renderers[i].color;

            float t = 0f;
            while (t < deathFadeTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / deathFadeTime);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    var c = startColors[i];
                    c.r *= 1f - 0.5f * k;
                    c.g *= 1f - 0.6f * k;
                    c.b *= 1f - 0.6f * k;
                    c.a *= 1f - k;
                    renderers[i].color = c;
                }
                transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f - 0.3f * k), baseScale.z);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void OnClipFinished(UnitAnimState state)
        {
            if (state == UnitAnimState.Attack) Animator.Play(UnitAnimState.Idle, true);
        }
    }
}
