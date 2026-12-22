using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Units
{
    /// <summary>Một hoạt ảnh dạng flipbook: khung thân + khung mask (tô màu đội).</summary>
    [Serializable]
    public class SpriteAnimClip
    {
        public Sprite[] frames = Array.Empty<Sprite>();
        [Tooltip("Khung mask cùng số lượng với frames, có thể để trống.")]
        public Sprite[] maskFrames = Array.Empty<Sprite>();
        public float fps = 12f;
        public bool loop = true;

        public bool IsValid => frames != null && frames.Length > 0;
        public float Duration => IsValid ? frames.Length / Mathf.Max(0.01f, fps) : 0f;
    }

    /// <summary>Bộ hoạt ảnh của một phe (Alive hoặc Undead).</summary>
    [Serializable]
    public class UnitSkin
    {
        public UnitFaction faction;
        public SpriteAnimClip idle = new SpriteAnimClip();
        public SpriteAnimClip walk = new SpriteAnimClip();
        public SpriteAnimClip attack = new SpriteAnimClip { loop = false };

        public SpriteAnimClip Get(UnitAnimState state)
        {
            switch (state)
            {
                case UnitAnimState.Walk: return walk.IsValid ? walk : idle;
                case UnitAnimState.Attack: return attack.IsValid ? attack : idle;
                default: return idle;
            }
        }
    }

    [Serializable]
    public struct UnitStats
    {
        public int maxHealth;
        public int damage;
        public float attackRange;
        public float attackCooldown;
        public float moveSpeed;
        public int cost;
    }

    /// <summary>Dữ liệu của một loại unit. Mỗi loại unit có một asset riêng + một prefab riêng.</summary>
    [CreateAssetMenu(menuName = "GameThuThanh/Unit Definition", fileName = "UnitDefinition")]
    public class UnitDefinition : ScriptableObject
    {
        [Header("Định danh")]
        public string unitId;
        public string displayName;
        public Sprite icon;
        public GameObject prefab;
        [Tooltip("Sprite gốc của unit này quay mặt sang trái. Bộ sprite hiện tại đều quay phải.")]
        public bool artFacesLeft = false;

        [Header("Chỉ số")]
        public UnitStats stats = new UnitStats
        {
            maxHealth = 100, damage = 10, attackRange = 1f, attackCooldown = 1f, moveSpeed = 1.5f, cost = 50,
        };

        [Header("Hoạt ảnh theo phe")]
        public List<UnitSkin> skins = new List<UnitSkin>();

        public bool HasFaction(UnitFaction faction) => GetSkin(faction) != null;

        public UnitSkin GetSkin(UnitFaction faction)
        {
            foreach (var s in skins)
                if (s != null && s.faction == faction) return s;
            return null;
        }

        /// <summary>Lấy skin của phe yêu cầu, nếu không có thì lấy skin đầu tiên.</summary>
        public UnitSkin GetSkinOrDefault(UnitFaction faction)
        {
            var s = GetSkin(faction);
            return s ?? (skins.Count > 0 ? skins[0] : null);
        }
    }
}
