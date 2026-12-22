using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Units
{
    /// <summary>Danh sách tất cả loại unit. Dùng để tra cứu / spawn theo unitId.</summary>
    [CreateAssetMenu(menuName = "GameThuThanh/Unit Database", fileName = "UnitDatabase")]
    public class UnitDatabase : ScriptableObject
    {
        public List<UnitDefinition> units = new List<UnitDefinition>();

        private Dictionary<string, UnitDefinition> _lookup;

        public UnitDefinition Get(string unitId)
        {
            if (_lookup == null || _lookup.Count != units.Count)
            {
                _lookup = new Dictionary<string, UnitDefinition>();
                foreach (var u in units)
                    if (u != null && !string.IsNullOrEmpty(u.unitId)) _lookup[u.unitId] = u;
            }
            return _lookup.TryGetValue(unitId, out var def) ? def : null;
        }

        /// <summary>Tạo unit từ prefab của loại unit đó.</summary>
        public Unit Spawn(string unitId, UnitFaction faction, Vector3 position, Color teamColor, Transform parent = null)
        {
            var def = Get(unitId);
            if (def == null || def.prefab == null)
            {
                Debug.LogWarning($"[UnitDatabase] Không tìm thấy unit hoặc prefab: {unitId}");
                return null;
            }
            var go = Instantiate(def.prefab, position, Quaternion.identity, parent);
            var unit = go.GetComponent<Unit>();
            if (unit != null) unit.Setup(faction, teamColor);
            return unit;
        }

        private void OnValidate() => _lookup = null;
    }
}
