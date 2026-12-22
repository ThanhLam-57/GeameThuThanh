using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameThuThanh.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameThuThanh.Battle.EditorTools
{
    /// <summary>Tạo scene Battle: map từ Tai Nguyen/Map + 2 đội quân đánh nhau.</summary>
    public static class BattleSceneBuilder
    {
        private const string MapRoot = "Assets/Tai Nguyen/Map";
        private const string VfxRoot = "Assets/Tai Nguyen/VFX";
        private const string ScenePath = "Assets/Scenes/Battle.unity";
        private const float MapTileWorldSize = 10.24f;

        internal static readonly Dictionary<MapSeason, string[]> SeasonLayers = new Dictionary<MapSeason, string[]>
        {
            {
                MapSeason.Spring, new[]
                {
                    "Spring/T_Plains_Base", "Spring/T_Plains_Fields", "Spring/T_Plains_Grass",
                    "Spring/T_Plains_Plants", "Spring/T_Plains_Flowers", "Spring/T_Plains_Spring_Flowers",
                }
            },
            {
                MapSeason.Autumn, new[]
                {
                    "Autumn/T_Plains_Autumn_Base", "Autumn/T_Plains_Autumn_Fields01", "Autumn/T_Plains_Autumn_Grass02",
                    "Autumn/T_Plains_Autumn_Plants", "Autumn/T_Plains_Autumn_Leaves", "Autumn/T_Plains_Autumn_Flowers",
                }
            },
            {
                MapSeason.Winter, new[]
                {
                    "Winter/T_Plains_Winter_Base", "Winter/T_Plains_Winter_Fields", "Winter/T_Plains_Winter_SnowFields",
                    "Winter/T_Plains_Winter_Grass", "Winter/T_Plains_Winter_Stones", "Winter/T_Plains_Winter_SnowDots",
                }
            },
        };

        [MenuItem("Tools/Battle/Chuẩn bị texture Map + đạn", priority = 0)]
        public static void ImportTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { MapRoot }))
                ConfigureMapTexture(AssetDatabase.GUIDToAssetPath(guid));

            ConfigureSingleSprite($"{VfxRoot}/Sprites/T_Arrow_Alive.png", 160f);
            ConfigureSingleSprite($"{VfxRoot}/Sprites/T_Arrow_Undead.png", 160f);
            SliceGrid($"{VfxRoot}/Mage/T_Magic_Projectile_Alive.png", 2, 2, 380f);
            SliceGrid($"{VfxRoot}/Mage/T_Magic_Projectile_Undead.png", 2, 2, 380f);
            AssetDatabase.Refresh();
            Debug.Log("[Battle] Đã cấu hình texture Map và đạn.");
        }

        [MenuItem("Tools/Battle/Tạo scene Battle", priority = 1)]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ImportTextures();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7f;
            cam.transform.position = new Vector3(0f, 0.8f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.25f, 0.33f, 0.2f);
            camGo.AddComponent<AudioListener>();

            var mapGo = new GameObject("Map");
            var map = mapGo.AddComponent<BattleMap>();
            map.seasons = SeasonLayers.Select(kv => new SeasonLayers
            {
                season = kv.Key,
                layers = kv.Value.Select(LoadMapSprite).Where(s => s != null).ToList(),
            }).ToList();
            map.Build();

            var mgrGo = new GameObject("BattleManager");
            var mgr = mgrGo.AddComponent<BattleManager>();
            mgr.database = AssetDatabase.LoadAssetAtPath<UnitDatabase>("Assets/Game/Units/UnitDatabase.asset");
            var fxGo = new GameObject("BattleFx");
            var fx = fxGo.AddComponent<BattleFx>();
            fx.library = BattleFxLibraryBuilder.Build();
            mgr.fx = fx;
            mgr.map = map;

            mgr.leftArmy = new ArmyConfig
            {
                name = "Loài người",
                faction = UnitFaction.Alive,
                teamColor = new Color(0.25f, 0.55f, 1f),
                rows = new List<FormationRow>
                {
                    new FormationRow { unitId = "Knight", count = 6 },
                    new FormationRow { unitId = "Paladin", count = 4 },
                    new FormationRow { unitId = "Cavalryman", count = 3 },
                    new FormationRow { unitId = "Archer", count = 6 },
                    new FormationRow { unitId = "Mage", count = 3 },
                    new FormationRow { unitId = "Archmage", count = 2 },
                    new FormationRow { unitId = "Wizard", count = 2 },
                },
            };
            mgr.rightArmy = new ArmyConfig
            {
                name = "Undead",
                faction = UnitFaction.Undead,
                teamColor = new Color(1f, 0.3f, 0.3f),
                rows = new List<FormationRow>
                {
                    new FormationRow { unitId = "Knight", count = 7 },
                    new FormationRow { unitId = "Peasant", count = 8 },
                    new FormationRow { unitId = "Cavalryman", count = 4 },
                    new FormationRow { unitId = "Archer", count = 7 },
                    new FormationRow { unitId = "Mage", count = 4 },
                    new FormationRow { unitId = "Wizard", count = 2 },
                },
            };

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"[Battle] Đã tạo {ScenePath}. Bấm Play để xem 2 bên đánh nhau.");
        }

        // ------------------------------------------------------------------ texture

        private static void ConfigureMapTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.GetSourceTextureWidthAndHeight(out int width, out _);

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.Sprite;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect; // bắt buộc để lát (Tiled)
            settings.spritePixelsPerUnit = width / MapTileWorldSize;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.wrapMode = TextureWrapMode.Repeat;
            settings.npotScale = TextureImporterNPOTScale.None;
            settings.mipmapEnabled = true;
            settings.alphaIsTransparency = true;
            importer.SetTextureSettings(settings);
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        private static void ConfigureSingleSprite(string path, float ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void SliceGrid(string path, int cols, int rows, float ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            float cw = (float)w / cols, ch = (float)h / rows;
            string baseName = Path.GetFileNameWithoutExtension(path);
            var rects = new List<SpriteRect>();
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                string name = $"{baseName}_{r * cols + c:00}";
                rects.Add(new SpriteRect
                {
                    name = name,
                    spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
                    rect = new Rect(c * cw, h - (r + 1) * ch, cw, ch),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                });
            }
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                ?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        internal static Sprite LoadMapSprite(string relative) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{MapRoot}/{relative}.png");

        private static Sprite[] LoadSprites(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => s.name, System.StringComparer.Ordinal).ToArray();

        internal static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
