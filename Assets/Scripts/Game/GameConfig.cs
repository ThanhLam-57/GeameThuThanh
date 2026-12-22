using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Game
{
    [Serializable]
    public class BuildingDef
    {
        public string id = "hut";
        public string displayName = "Nhà dân";
        [Tooltip("unitId trong UnitDatabase")] public string unitId = "Peasant";
        public string unitName = "Nông dân";
        public Texture2D icon;
        public int buildCost = 10;
        public int upgradeBaseCost = 12;
        [Tooltip("Mở bằng nâng cấp nào trong cây (để trống = có sẵn)")]
        public string unlockTalent = "";
    }

    [Serializable]
    public class EnemyDef
    {
        public string unitId = "Peasant";
        public string displayName = "Nông dân";
        [Tooltip("Giá sức mạnh trong ngân sách của màn")] public int power = 1;
        [Tooltip("Vàng / Linh hồn nhận khi hạ")] public int bounty = 2;
        [Tooltip("Xuất hiện từ màn")] public int fromLevel = 1;
    }

    public enum TalentEffect
    {
        StartGold,
        Income,
        Bounty,
        Refund,
        WallHealth,
        WallRegen,
        WallArchers,
        Damage,
        Health,
        Drill,
        March,
        SkillRain,
        SkillHorn,
        Unlock,
    }

    [Serializable]
    public class TalentDef
    {
        public string id = "";
        public string displayName = "";
        [TextArea] public string description = "";
        public string branch = "Kinh tế";
        public TalentEffect effect;
        [Tooltip("Giá trị mỗi bậc")] public float value;
        public int maxRank = 1;
        public int baseCost = 10;
        [Tooltip("Giá bậc sau = giá gốc × hệ số ^ số bậc đã mua")] public float costGrowth = 2f;
        public string requires = "";
        public Texture2D icon;

        public int CostForRank(int ownedRanks) => Mathf.RoundToInt(baseCost * Mathf.Pow(costGrowth, ownedRanks));
    }

    [Serializable]
    public class UiTextures
    {
        public Texture2D panel, plate, plateGold, plateRed, slot, coin, soul, crown, enemyIcon, armyIcon, demolish;
        public Texture2D talentFrame, talentFrameLocked, talentFrameMaxed, talentFrameUnaffordable, talentIconBg, talentIconBgDisabled, lockIcon;
        public Texture2D barTrack, barFill, bossBarFrame, bossBarFill, tooltip, wallBackdrop;
    }

    /// <summary>Toàn bộ số liệu của game. Tạo bằng Tools → Giữ Thành → Tạo game.</summary>
    [CreateAssetMenu(menuName = "GameThuThanh/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Chung")]
        public int levelCount = 20;
        public int[] bossLevels = { 5, 10, 15, 20 };
        public int startGold = 40;
        public float baseIncome = 1f;
        public float wallHealth = 600f;
        public float waveInterval = 9f;
        public float firstWaveDelay = 2f;
        [Range(0f, 1f)] public float demolishRefund = 0.5f;
        public float buildCostGrowth = 1.7f;
        public float upgradeCostGrowth = 1.6f;
        public int maxBuildingLevel = 10;
        public int gridColumns = 4;
        public int gridRows = 3;
        [Tooltip("Nhân sát thương mọi lính (cả hai phe)")]
        public float globalDamage = 1.5f;

        [Header("Chiến trường")]
        public float wallX = -14f;
        public float fieldMinY = -4.2f;
        public float fieldMaxY = 7.4f;
        public float enemySpawnX = 18.5f;
        public float allyHoldX = 6f;
        public float allyAggro = 9f;
        public float enemyAggro = 6f;

        [Header("Địch")]
        public float powerBudgetBase = 35f;
        public float powerBudgetGrowth = 1.35f;
        public float durationBase = 50f;
        public float durationPerLevel = 5f;
        [Tooltip("Máu và sát thương địch tăng mỗi màn")] public float enemyScalePerLevel = 0.06f;
        public float enemyStartRate = 0.4f;
        [Tooltip("Màn càng cao, địch càng nghiêng về loại mạnh (đỡ đông quá)")]
        public float strongBiasPerLevel = 0.06f;
        [Tooltip("Sức mạnh mỗi toán địch kéo đến cùng lúc")]
        public float packPowerBase = 4f;
        public float packPowerPerLevel = 2.5f;
        public float packSpread = 2.5f;
        public string bossUnitId = "Paladin";
        public string bossName = "Chúa Tể Xương";
        public float bossHealth = 4000f;
        public float bossDamageMultiplier = 5f;
        public float bossScale = 2f;
        public int bossBounty = 500;
        [Range(0f, 1f)] public float bossSpawnAt = 0.6f;
        public int firstClearBonusPerLevel = 25;

        [Header("Kỹ năng")]
        public float rainCooldown = 25f;
        public float rainRadius = 2.5f;
        public float[] rainDamage = { 40f, 70f, 110f };
        public float hornCooldown = 40f;
        public float[] hornBonus = { 0.25f, 0.35f, 0.45f };
        public float[] hornDuration = { 6f, 8f, 10f };

        [Header("Tái thiết")]
        public float crownBonus = 0.1f;

        public List<BuildingDef> buildings = new List<BuildingDef>();
        public List<EnemyDef> enemies = new List<EnemyDef>();
        public List<TalentDef> talents = new List<TalentDef>();
        public UiTextures ui = new UiTextures();

        public TalentDef Talent(string id) => talents.Find(t => t.id == id);
        public BuildingDef Building(string id) => buildings.Find(b => b.id == id);
        public EnemyDef Enemy(string unitId) => enemies.Find(e => e.unitId == unitId);
        public bool IsBossLevel(int level) => Array.IndexOf(bossLevels, level) >= 0;
        public float LevelDuration(int level) => durationBase + durationPerLevel * level;

        public Battle.MapSeason Season(int level) =>
            level <= 7 ? Battle.MapSeason.Spring : level <= 14 ? Battle.MapSeason.Autumn : Battle.MapSeason.Winter;
    }
}
