using System;
using System.Collections.Generic;
using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>Loại giáp, quyết định âm thanh khi bị đánh trúng.</summary>
    public enum ArmorType
    {
        Body = 0,    // vải / thịt: Mage, Archmage, Wizard
        Leather = 1, // da: Archer, Peasant
        Metal = 2,   // giáp sắt: Knight, Paladin
        Mounted = 3, // cưỡi ngựa: Cavalryman
    }

    [Serializable]
    public class SoundSet
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();
        [Range(0f, 1f)] public float volume = 0.6f;
        public float pitchJitter = 0.06f;
        [Tooltip("Tối đa bao nhiêu tiếng của nhóm này vang cùng lúc")]
        public int maxVoices = 3;

        public bool HasClips => clips != null && clips.Length > 0;
    }

    [Serializable]
    public class FlipbookFx
    {
        public Sprite[] frames = Array.Empty<Sprite>();
        public float fps = 24f;
        [Tooltip("Kích thước (đơn vị thế giới) theo chiều lớn nhất")]
        public float size = 1f;
        public Color tint = Color.white;
        public Vector2 offset;
        public bool randomRotation;
        public bool randomFlip = true;

        public bool IsValid => frames != null && frames.Length > 0;
    }

    [Serializable]
    public class ProjectileFx
    {
        public Sprite[] frames = Array.Empty<Sprite>();
        public float fps = 12f;
        public float size = 0.6f;
        public bool rotateToVelocity = true;
        public float rotationOffset;
        public float speed = 9f;
        public float arc = 1f;
        [Tooltip("Màu vệt bay (alpha = 0 để tắt)")]
        public Color trailColor = new Color(1f, 1f, 1f, 0f);
        public float trailWidth = 0.15f;
        public float trailTime = 0.15f;
        [Tooltip("Bán kính sát thương lan khi nổ (0 = chỉ trúng mục tiêu)")]
        public float splashRadius;
        [Range(0f, 1f)] public float splashDamage = 0.5f;

        public bool IsValid => frames != null && frames.Length > 0;
    }

    /// <summary>Hiệu ứng hình ảnh + âm thanh của một loại unit ở một phe.</summary>
    [Serializable]
    public class UnitFxEntry
    {
        public string unitId;
        public UnitFaction faction;
        public ArmorType armor;

        [Header("Âm thanh")]
        [Tooltip("Bắt đầu đòn: kéo cung, vận phép...")] public SoundSet attackStart = new SoundSet();
        [Tooltip("Lúc ra đòn: bắn tên, phóng phép, hồi máu")] public SoundSet attackRelease = new SoundSet();
        [Tooltip("Đánh trúng mục tiêu mặc vải / thịt")] public SoundSet hitBody = new SoundSet();
        [Tooltip("Đánh trúng mục tiêu mặc giáp da")] public SoundSet hitLeather = new SoundSet();
        [Tooltip("Đánh trúng mục tiêu mặc giáp sắt")] public SoundSet hitMetal = new SoundSet();
        [Tooltip("Đánh trúng kỵ binh")] public SoundSet hitMounted = new SoundSet();
        public SoundSet pain = new SoundSet();
        public SoundSet death = new SoundSet();
        [Tooltip("Bắt đầu xung phong (kỵ binh)")] public SoundSet chargeStart = new SoundSet();
        [Tooltip("Cú đánh đầu tiên sau khi xung phong")] public SoundSet chargeHit = new SoundSet();
        [Tooltip("Đánh / bắn trúng tường thành")] public SoundSet hitWall = new SoundSet();

        [Header("Hình ảnh")]
        public FlipbookFx impactFx = new FlipbookFx();
        public FlipbookFx deathFx = new FlipbookFx();
        public ProjectileFx projectile = new ProjectileFx();
        public Sprite[] corpses = Array.Empty<Sprite>();
        public bool bleeds = true;

        public bool CanCharge => chargeStart.HasClips || chargeHit.HasClips;

        public SoundSet HitSound(ArmorType target)
        {
            var s = target switch
            {
                ArmorType.Metal => hitMetal,
                ArmorType.Leather => hitLeather,
                ArmorType.Mounted => hitMounted,
                _ => hitBody,
            };
            if (s.HasClips) return s;
            if (hitMetal.HasClips) return hitMetal;
            if (hitLeather.HasClips) return hitLeather;
            return hitBody;
        }
    }

    /// <summary>Thư viện hiệu ứng trận đánh. Tạo / cập nhật bằng Tools → Battle → Tạo thư viện hiệu ứng.</summary>
    [CreateAssetMenu(menuName = "GameThuThanh/Battle Fx Library", fileName = "BattleFxLibrary")]
    public class BattleFxLibrary : ScriptableObject
    {
        public List<UnitFxEntry> units = new List<UnitFxEntry>();

        [Header("Đánh trúng (chung)")]
        public Sprite[] hitSparks = Array.Empty<Sprite>();
        public float hitSparkSize = 0.9f;
        public Sprite[] bloodSmall = Array.Empty<Sprite>();
        public Sprite[] bloodBig = Array.Empty<Sprite>();
        public Sprite[] bodyParts = Array.Empty<Sprite>();
        public Color aliveBlood = new Color(0.55f, 0.07f, 0.06f, 1f);
        public Color undeadBlood = new Color(0.25f, 0.45f, 0.3f, 1f);

        [Header("Hồi máu / xung phong")]
        public FlipbookFx healFx = new FlipbookFx();
        public FlipbookFx chargeDust = new FlipbookFx();

        [Header("Xác chết")]
        public float corpseSize = 1.1f;
        public float corpseLifetime = 30f;
        public float bloodDecalLifetime = 20f;

        [Header("Trận đánh")]
        public SoundSet battleStart = new SoundSet();
        public SoundSet battleCharge = new SoundSet();
        public SoundSet victory = new SoundSet();
        public SoundSet defeat = new SoundSet();
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.3f;
        public AudioClip[] ambienceSpring = Array.Empty<AudioClip>();
        public AudioClip[] ambienceAutumn = Array.Empty<AudioClip>();
        public AudioClip[] ambienceWinter = Array.Empty<AudioClip>();
        [Range(0f, 1f)] public float ambienceVolume = 0.4f;

        [Header("Giao diện / công trình / kỹ năng")]
        public AudioClip menuMusic;
        public SoundSet uiClick = new SoundSet();
        public SoundSet uiHover = new SoundSet();
        public SoundSet buildSet = new SoundSet();
        public SoundSet buildUpgrade = new SoundSet();
        public SoundSet buildDemolish = new SoundSet();
        public SoundSet talentBuy = new SoundSet();
        public SoundSet talentFail = new SoundSet();
        public SoundSet wallDestroy = new SoundSet();
        public SoundSet skillReady = new SoundSet();
        public SoundSet rallyCast = new SoundSet();
        public SoundSet waveSpawn = new SoundSet();

        public UnitFxEntry Get(string unitId, UnitFaction faction)
        {
            UnitFxEntry fallback = null;
            foreach (var e in units)
            {
                if (e == null || e.unitId != unitId) continue;
                if (e.faction == faction) return e;
                fallback ??= e;
            }
            return fallback;
        }

        public AudioClip[] Ambience(MapSeason season) => season switch
        {
            MapSeason.Autumn => ambienceAutumn,
            MapSeason.Winter => ambienceWinter,
            _ => ambienceSpring,
        };
    }
}
