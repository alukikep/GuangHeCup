using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Ashfall.Tools
{
    /// <summary>Import settings, layers, tile assets and shared asset helpers.</summary>
    public static class AshfallArt
    {
        public const string ArtRoot = "Assets/Art";
        public const string TileRoot = "Assets/Tiles";
        public const string MaterialRoot = "Assets/Materials";
        public const int PPU = 16;

        public static readonly string[] SolidTileNames =
        {
            "tile_top_0", "tile_top_1", "tile_top_2",
            "tile_fill_0", "tile_fill_1", "tile_fill_2", "tile_fill_dark",
            "tile_wall_0", "tile_wall_1"
        };

        public static readonly string[] BackgroundTileNames = { "tile_bg_0", "tile_bg_1" };
        public static readonly string[] DecoTopTileNames = { "deco_vines", "deco_rubble", "deco_chain", "deco_web" };

        public static Dictionary<string, Tile> Tiles = new Dictionary<string, Tile>();

        // ---------------------------------------------------------------- layers
        public static void EnsureLayers()
        {
            string[] wanted = { "Ground", "Player", "Enemy", "Background", "FX", "Platform" };
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError("[Ashfall] Could not open TagManager.asset");
                return;
            }
            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty layers = so.FindProperty("layers");
            if (layers == null) return;

            foreach (string layerName in wanted)
            {
                bool exists = false;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    if (layers.GetArrayElementAtIndex(i).stringValue == layerName) { exists = true; break; }
                }
                if (exists) continue;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    SerializedProperty p = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(p.stringValue))
                    {
                        p.stringValue = layerName;
                        break;
                    }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        public static int GetLayerIndex(string name)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return 0;
            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty layers = so.FindProperty("layers");
            if (layers == null) return 0;
            for (int i = 0; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;
            return 0;
        }

        // ---------------------------------------------------------------- importers
        public static void ConfigureImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png")) continue;
                ConfigureImporter(path);
            }
            AssetDatabase.Refresh();
        }

        private static void ConfigureImporter(string path)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;

            bool isCharacter = path.Contains("/Player/") || path.Contains("/Enemy/");
            bool isPanel = path.EndsWith("ui_panel.png");
            int alignment = isCharacter ? (int)SpriteAlignment.BottomCenter : (int)SpriteAlignment.Center;

            TextureImporterSettings settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            bool changed =
                ti.textureType != TextureImporterType.Sprite ||
                ti.spriteImportMode != SpriteImportMode.Single ||
                ti.filterMode != FilterMode.Point ||
                ti.textureCompression != TextureImporterCompression.Uncompressed ||
                ti.mipmapEnabled ||
                !ti.alphaIsTransparency ||
                Mathf.Abs(ti.spritePixelsPerUnit - PPU) > 0.01f ||
                settings.spriteAlignment != alignment ||
                settings.spriteMeshType != SpriteMeshType.FullRect ||
                settings.spriteExtrude != 0 ||
                (isPanel && settings.spriteBorder != new Vector4(4, 4, 4, 4));

            if (!changed) return;

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            ti.spritePixelsPerUnit = PPU;
            ti.npotScale = TextureImporterNPOTScale.None;

            ti.ReadTextureSettings(settings);
            settings.spriteAlignment = alignment;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            settings.spritePixelsPerUnit = PPU;
            settings.spriteBorder = isPanel ? new Vector4(4, 4, 4, 4) : Vector4.zero;
            settings.alphaIsTransparency = true;
            settings.filterMode = FilterMode.Point;
            settings.mipmapEnabled = false;
            settings.npotScale = TextureImporterNPOTScale.None;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
        }

        // ---------------------------------------------------------------- assets
        public static Sprite LoadSprite(string relativePath)
        {
            string path = ArtRoot + "/" + relativePath;
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning("[Ashfall] Missing sprite: " + path);
            return s;
        }

        public static Sprite[] LoadSequence(string folder, string prefix, int count)
        {
            Sprite[] result = new Sprite[count];
            for (int i = 0; i < count; i++)
                result[i] = LoadSprite(folder + "/" + prefix + i + ".png");
            return result;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        public static Tile GetTile(string name)
        {
            if (Tiles.TryGetValue(name, out Tile t)) return t;
            Tile loaded = AssetDatabase.LoadAssetAtPath<Tile>(TileRoot + "/" + name + ".asset");
            if (loaded != null) Tiles[name] = loaded;
            return loaded;
        }

        public static void CreateTiles()
        {
            EnsureFolder(TileRoot);
            Tiles.Clear();
            foreach (string name in SolidTileNames) CreateTile(name, true);
            foreach (string name in BackgroundTileNames) CreateTile(name, false);
            foreach (string name in DecoTopTileNames) CreateTile(name, false);
            AssetDatabase.SaveAssets();
        }

        private static void CreateTile(string name, bool collides)
        {
            string spritePath = ArtRoot + "/Tiles/" + name + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null)
            {
                Debug.LogWarning("[Ashfall] Missing tile sprite " + spritePath);
                return;
            }
            string assetPath = TileRoot + "/" + name + ".asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(assetPath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, assetPath);
            }
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.colliderType = collides ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
            Tiles[name] = tile;
        }

        public static PhysicsMaterial2D EnsureNoFrictionMaterial()
        {
            EnsureFolder(MaterialRoot);
            string path = MaterialRoot + "/NoFriction.physicsMaterial2D";
            PhysicsMaterial2D mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial2D("NoFriction");
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.friction = 0f;
            mat.bounciness = 0f;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- world helpers
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        public static GameObject CreateSpriteObject(string name, Sprite sprite, Vector3 position, int sortingOrder, Transform parent = null)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return go;
        }
    }
}
