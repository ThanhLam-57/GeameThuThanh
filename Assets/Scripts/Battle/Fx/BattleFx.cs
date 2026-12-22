using System.Collections.Generic;
using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>
    /// Phát hiệu ứng hình ảnh + âm thanh của trận đánh dựa trên BattleFxLibrary.
    /// Đặt 1 object trong scene; AI và đạn gọi qua BattleFx.Instance.
    /// </summary>
    public class BattleFx : MonoBehaviour
    {
        public static BattleFx Instance { get; private set; }

        public BattleFxLibrary library;

        [Header("Âm thanh")]
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        public int voiceCount = 40;
        [Tooltip("Độ lệch trái/phải theo vị trí trên màn hình")]
        [Range(0f, 1f)] public float stereoSpread = 0.6f;
        public bool playMusic = true;
        public bool playAmbience = true;

        [Header("Hình ảnh")]
        [Range(0f, 1f)] public float painChance = 0.35f;
        public int decalSortingOrder = -20000;
        public int fxSortingBoost = 3;

        private class Voice
        {
            public AudioSource source;
            public SoundSet set;
            public float endTime;
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private AudioSource _music;
        private AudioSource _ambience;
        private int _decalCounter;

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < voiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices.Add(new Voice { source = src });
            }
            _music = CreateLoopSource();
            _ambience = CreateLoopSource();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateLoopSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        // ================================================================ Nhạc nền

        public void StartBackground(MapSeason season)
        {
            if (library == null) return;
            if (library.music != null) PlayMusic(library.music);
            var amb = library.Ambience(season);
            if (playAmbience && amb != null && amb.Length > 0)
            {
                _ambience.clip = amb[Random.Range(0, amb.Length)];
                _ambience.volume = library.ambienceVolume;
                _ambience.Play();
            }
        }

        /// <summary>Đổi nhạc nền (vd. nhạc menu / nhạc trận). null = tắt.</summary>
        public void PlayMusic(AudioClip clip)
        {
            if (_music == null || _music.clip == clip) return;
            _music.clip = clip;
            _music.volume = library != null ? library.musicVolume : 0.3f;
            if (clip != null && playMusic) _music.Play();
            else _music.Stop();
        }

        public void StopAmbience()
        {
            if (_ambience != null) _ambience.Stop();
        }

        /// <summary>Âm thanh giao diện (không lệch trái phải).</summary>
        public void PlayUi(SoundSet set) => Play(set, Camera.main != null ? Camera.main.transform.position : Vector3.zero);

        /// <summary>Lính đánh / bắn trúng tường thành.</summary>
        public void OnWallHit(Unit attacker, Vector3 position)
        {
            var e = Entry(attacker);
            Play(e != null && e.hitWall.HasClips ? e.hitWall : e?.hitMetal, position, 0.8f);
            if (Random.value < 0.5f) SpawnSpark(position, 20000);
        }

        public void ToggleMusic()
        {
            playMusic = !playMusic;
            if (playMusic)
            {
                if (_music.clip != null && !_music.isPlaying) _music.Play();
            }
            else _music.Pause();
        }

        // ================================================================ Âm thanh

        public void Play(SoundSet set, Vector3 position, float volumeScale = 1f)
        {
            if (set == null || !set.HasClips) return;
            float now = Time.unscaledTime;

            int active = 0;
            Voice free = null;
            Voice oldest = null;
            foreach (var v in _voices)
            {
                bool playing = v.endTime > now;
                if (playing && v.set == set) active++;
                if (!playing && free == null) free = v;
                if (oldest == null || v.endTime < oldest.endTime) oldest = v;
            }
            if (active >= Mathf.Max(1, set.maxVoices)) return;
            var voice = free ?? oldest;

            var clip = set.clips[Random.Range(0, set.clips.Length)];
            if (clip == null) return;
            var src = voice.source;
            src.Stop();
            src.clip = clip;
            src.volume = set.volume * sfxVolume * volumeScale;
            src.pitch = 1f + Random.Range(-set.pitchJitter, set.pitchJitter);
            src.panStereo = Pan(position);
            src.Play();
            voice.set = set;
            voice.endTime = now + clip.length / Mathf.Max(0.1f, src.pitch);
        }

        private float Pan(Vector3 position)
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return 0f;
            float halfW = cam.orthographicSize * cam.aspect;
            return Mathf.Clamp((position.x - cam.transform.position.x) / Mathf.Max(0.01f, halfW), -1f, 1f) * stereoSpread;
        }

        // ================================================================ Sự kiện trận đánh

        public UnitFxEntry Entry(Unit u) =>
            library != null && u != null && u.definition != null ? library.Get(u.definition.unitId, u.faction) : null;

        public ArmorType Armor(Unit u) => Entry(u)?.armor ?? ArmorType.Body;

        /// <summary>Gắn vào unit vừa spawn: kêu đau, nháy màu, chảy máu, chết.</summary>
        public void Register(Unit unit)
        {
            unit.HealthChanged += OnHealthChanged;
            unit.Died += OnDied;
            if (!unit.TryGetComponent<FxHitFlash>(out _)) unit.gameObject.AddComponent<FxHitFlash>();
        }

        public void OnBattleStart() => Play(library != null ? library.battleStart : null, Vector3.zero);

        public void OnFightBegins() => Play(library != null ? library.battleCharge : null, Vector3.zero);

        public void OnBattleEnd(bool victory) =>
            Play(library == null ? null : victory ? library.victory : library.defeat, Vector3.zero);

        public void OnAttackStart(Unit attacker) => Play(Entry(attacker)?.attackStart, attacker.transform.position);

        public void OnRelease(Unit attacker) => Play(Entry(attacker)?.attackRelease, attacker.transform.position);

        public void OnChargeStart(Unit attacker) => Play(Entry(attacker)?.chargeStart, attacker.transform.position);

        /// <summary>Đòn cận chiến trúng mục tiêu.</summary>
        public void OnMeleeHit(Unit attacker, Unit target, bool charged)
        {
            var e = Entry(attacker);
            Vector3 hitPos = HitPoint(target);
            Play(e?.HitSound(Armor(target)), hitPos);
            if (charged)
            {
                Play(e?.chargeHit, hitPos);
                if (library != null) SpawnFlipbook(library.chargeDust, target.transform.position, OrderAbove(target));
            }

            if (e != null && e.impactFx.IsValid)
                SpawnFlipbook(e.impactFx, hitPos, OrderAbove(target), attacker.Animator.FacingLeft);
            else
                SpawnSpark(hitPos, OrderAbove(target));
        }

        /// <summary>Đạn chạm mục tiêu hoặc chạm đất.</summary>
        public void OnProjectileImpact(UnitFxEntry attackerFx, Unit target, Vector3 position, bool facingLeft)
        {
            int order = target != null ? OrderAbove(target) : Mathf.RoundToInt(-position.y * 100f) * 4 + fxSortingBoost;
            if (target != null) Play(attackerFx?.HitSound(Armor(target)), position);
            else Play(attackerFx?.hitBody, position);

            if (attackerFx != null && attackerFx.impactFx.IsValid)
                SpawnFlipbook(attackerFx.impactFx, position, order, facingLeft);
            else if (target != null)
                SpawnSpark(position, order);
        }

        public void OnHeal(Unit healer, Unit target)
        {
            if (library == null || target == null) return;
            var fx = library.healFx;
            if (!fx.IsValid) return;
            var tinted = new FlipbookFx
            {
                frames = fx.frames, fps = fx.fps, size = fx.size, offset = fx.offset, randomFlip = fx.randomFlip,
                tint = target.faction == UnitFaction.Undead ? new Color(0.6f, 1f, 0.7f, 0.95f) : fx.tint,
            };
            SpawnFlipbook(tinted, target.transform.position, OrderAbove(target), false, target.transform);
        }

        private void OnHealthChanged(Unit unit, int delta)
        {
            if (delta >= 0 || unit.IsDead) return;
            if (unit.TryGetComponent(out FxHitFlash flash) && unit.Animator != null)
                flash.Flash(unit.Animator.body, new Color(1f, 0.45f, 0.45f), 0.15f);

            var e = Entry(unit);
            if (e != null && e.bleeds && library != null && Random.value < 0.6f)
                SpawnBlood(unit.transform.position + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.15f, 0.1f)),
                    false, BloodColor(unit));

            if (Random.value < painChance) Play(e?.pain, unit.transform.position, 0.8f);
        }

        private void OnDied(Unit unit)
        {
            var e = Entry(unit);
            Vector3 pos = unit.transform.position;
            Play(e?.death, pos);

            if (library != null && e != null && e.bleeds)
            {
                SpawnBlood(pos + new Vector3(0f, 0.1f, 0f), true, BloodColor(unit));
                SpawnBodyParts(pos + new Vector3(0f, 0.5f, 0f), unit.faction == UnitFaction.Undead ? 4 : 2, BloodColor(unit));
            }
            if (e != null && e.deathFx.IsValid) SpawnFlipbook(e.deathFx, pos, OrderAbove(unit));
            SpawnCorpse(unit, e);
        }

        // ================================================================ Tạo hiệu ứng

        private static Vector3 HitPoint(Unit target) =>
            target.transform.position + new Vector3(Random.Range(-0.15f, 0.15f), 0.55f + Random.Range(-0.1f, 0.15f), 0f);

        private int OrderAbove(Unit u) =>
            (u.Animator != null && u.Animator.body != null ? u.Animator.body.sortingOrder : 0) + fxSortingBoost;

        private Color BloodColor(Unit u) =>
            library == null ? Color.red : u.faction == UnitFaction.Undead ? library.undeadBlood : library.aliveBlood;

        public void SpawnFlipbook(FlipbookFx fx, Vector3 position, int sortingOrder, bool flipX = false, Transform follow = null)
        {
            if (fx == null || !fx.IsValid) return;
            var go = new GameObject("Fx_" + fx.frames[0].name);
            go.transform.position = position + (Vector3)fx.offset;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            sr.color = fx.tint;
            sr.flipX = flipX || (fx.randomFlip && Random.value < 0.5f);
            if (fx.randomRotation) go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * ScaleFor(fx.frames[0], fx.size);
            go.AddComponent<FxFlipbook>().Init(fx.frames, fx.fps, follow);
        }

        public void SpawnSpark(Vector3 position, int sortingOrder)
        {
            if (library == null || library.hitSparks.Length == 0) return;
            var sprite = library.hitSparks[Random.Range(0, library.hitSparks.Length)];
            var sr = NewSprite("Fx_Spark", sprite, position, sortingOrder, library.hitSparkSize, new Color(1f, 0.98f, 0.9f, 1f));
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            sr.gameObject.AddComponent<FxFade>().Init(0.13f, 0.6f, 0.7f);
        }

        public void SpawnBlood(Vector3 position, bool big, Color color)
        {
            if (library == null) return;
            var pool = big ? library.bloodBig : library.bloodSmall;
            if (pool == null || pool.Length == 0) return;
            var sprite = pool[Random.Range(0, pool.Length)];
            var sr = NewSprite("Fx_Blood", sprite, position, decalSortingOrder + (_decalCounter++ % 500),
                big ? Random.Range(0.9f, 1.3f) : Random.Range(0.25f, 0.45f), color);
            sr.flipX = Random.value < 0.5f;
            sr.gameObject.AddComponent<FxFade>().Init(library.bloodDecalLifetime, 0.3f);
        }

        public void SpawnBodyParts(Vector3 position, int count, Color color)
        {
            if (library == null || library.bodyParts.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var sprite = library.bodyParts[Random.Range(0, library.bodyParts.Length)];
                var sr = NewSprite("Fx_Part", sprite, position, Mathf.RoundToInt(-position.y * 100f) * 4 + fxSortingBoost,
                    Random.Range(0.25f, 0.4f), Color.Lerp(color, Color.white, 0.35f));
                var vel = new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(-0.8f, 0.8f));
                sr.gameObject.AddComponent<FxDebris>().Init(vel, Random.Range(3f, 5.5f), Random.Range(-540f, 540f), Random.Range(0.8f, 1.2f));
            }
        }

        public void SpawnCorpse(Unit unit, UnitFxEntry e)
        {
            if (library == null || e == null || e.corpses == null || e.corpses.Length == 0) return;
            var sprite = e.corpses[Random.Range(0, e.corpses.Length)];
            var sr = NewSprite("Corpse_" + unit.name, sprite, unit.transform.position + new Vector3(0f, 0.25f, 0f),
                decalSortingOrder + 1000 + (_decalCounter++ % 500), library.corpseSize, Color.white);
            sr.flipX = unit.Animator != null && unit.Animator.FacingLeft;
            sr.gameObject.AddComponent<FxFade>().Init(library.corpseLifetime, 0.15f);
        }

        private static SpriteRenderer NewSprite(string name, Sprite sprite, Vector3 position, int order, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.color = color;
            go.transform.localScale = Vector3.one * ScaleFor(sprite, size);
            return sr;
        }

        private static float ScaleFor(Sprite sprite, float size)
        {
            if (sprite == null) return 1f;
            var s = sprite.bounds.size;
            float max = Mathf.Max(s.x, s.y);
            return max > 0.0001f ? size / max : 1f;
        }
    }
}
