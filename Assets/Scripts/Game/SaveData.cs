using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Game
{
    [Serializable]
    public class TalentRank
    {
        public string id;
        public int rank;
    }

    /// <summary>Tiến độ người chơi, lưu bằng PlayerPrefs (JSON).</summary>
    [Serializable]
    public class SaveData
    {
        private const string Key = "GameThuThanh.Save.v1";

        public int souls;
        public int crowns;
        [Tooltip("Màn cao nhất đã thắng (0 = chưa thắng màn nào)")]
        public int highestCleared;
        public int totalSoulsEarned;
        public bool music = true;
        public List<TalentRank> talents = new List<TalentRank>();

        public int Rank(string id)
        {
            foreach (var t in talents) if (t.id == id) return t.rank;
            return 0;
        }

        public void SetRank(string id, int rank)
        {
            foreach (var t in talents)
                if (t.id == id) { t.rank = rank; return; }
            talents.Add(new TalentRank { id = id, rank = rank });
        }

        public static SaveData Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new SaveData();
            try { return JsonUtility.FromJson<SaveData>(json) ?? new SaveData(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] File lưu hỏng, tạo mới: {e.Message}");
                return new SaveData();
            }
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Các chỉ số đã cộng dồn từ cây nâng cấp và Vương miện, dùng trong một trận.</summary>
    public class RunModifiers
    {
        public int startGold;
        public float income;
        public float bountyMultiplier = 1f;
        public float goldMultiplier = 1f;
        public float refund;
        public float wallHealth;
        public float wallRegenPercent;
        public int wallArchers;
        public float damageMultiplier = 1f;
        public float healthMultiplier = 1f;
        public float waveInterval;
        public float speedMultiplier = 1f;
        public int rainRank;
        public int hornRank;
        public readonly HashSet<string> unlockedBuildings = new HashSet<string>();

        public static RunModifiers From(GameConfig cfg, SaveData save)
        {
            var m = new RunModifiers
            {
                startGold = cfg.startGold,
                income = cfg.baseIncome,
                refund = cfg.demolishRefund,
                wallHealth = cfg.wallHealth,
                waveInterval = cfg.waveInterval,
            };
            float wallPct = 0f, dmgPct = 0f, hpPct = 0f, bountyPct = 0f, drillPct = 0f, marchPct = 0f;

            foreach (var t in cfg.talents)
            {
                int r = save.Rank(t.id);
                if (r <= 0) continue;
                float v = t.value * r;
                switch (t.effect)
                {
                    case TalentEffect.StartGold: m.startGold += Mathf.RoundToInt(v); break;
                    case TalentEffect.Income: m.income += v; break;
                    case TalentEffect.Bounty: bountyPct += v; break;
                    case TalentEffect.Refund: m.refund += v; break;
                    case TalentEffect.WallHealth: wallPct += v; break;
                    case TalentEffect.WallRegen: m.wallRegenPercent += v; break;
                    case TalentEffect.WallArchers: m.wallArchers += Mathf.RoundToInt(v); break;
                    case TalentEffect.Damage: dmgPct += v; break;
                    case TalentEffect.Health: hpPct += v; break;
                    case TalentEffect.Drill: drillPct += v; break;
                    case TalentEffect.March: marchPct += v; break;
                    case TalentEffect.SkillRain: m.rainRank = r; break;
                    case TalentEffect.SkillHorn: m.hornRank = r; break;
                }
            }

            foreach (var b in cfg.buildings)
                if (string.IsNullOrEmpty(b.unlockTalent) || save.Rank(b.unlockTalent) > 0)
                    m.unlockedBuildings.Add(b.id);

            float crown = cfg.crownBonus * save.crowns;
            m.wallHealth *= 1f + wallPct;
            m.damageMultiplier = (1f + dmgPct) * (1f + crown);
            m.healthMultiplier = (1f + hpPct) * (1f + crown);
            m.bountyMultiplier = 1f + bountyPct;
            m.goldMultiplier = 1f + crown;
            m.waveInterval *= Mathf.Max(0.4f, 1f - drillPct);
            m.speedMultiplier = 1f + marchPct;
            m.refund = Mathf.Clamp01(m.refund);
            return m;
        }
    }
}
