using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameThuThanh.Battle
{
    public enum MapSeason
    {
        Spring,
        Autumn,
        Winter,
    }

    [Serializable]
    public class SeasonLayers
    {
        public MapSeason season;
        [Tooltip("Lớp đầu tiên là nền (Base), các lớp sau là lớp phủ trong suốt")]
        public List<Sprite> layers = new List<Sprite>();
    }

    /// <summary>
    /// Dựng bãi chiến trường từ tài nguyên Map: lát (tile) lớp nền + các lớp phủ cỏ/cây/hoa.
    /// Đổi mùa trong Inspector rồi bấm chuột phải component -> "Dựng lại map".
    /// </summary>
    public class BattleMap : MonoBehaviour
    {
        public MapSeason season = MapSeason.Spring;
        public Vector2 size = new Vector2(36f, 22f);
        public int baseSortingOrder = -32000;
        public List<SeasonLayers> seasons = new List<SeasonLayers>();

        private void Awake() => Build();

        [ContextMenu("Dựng lại map")]
        public void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            var set = seasons.Find(s => s.season == season);
            if (set == null) return;

            for (int i = 0; i < set.layers.Count; i++)
            {
                var sprite = set.layers[i];
                if (sprite == null) continue;
                var go = new GameObject($"{i:00}_{sprite.name}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = size;
                sr.sortingOrder = baseSortingOrder + i;
            }
        }
    }
}
