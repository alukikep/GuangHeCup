using System.Collections.Generic;
using Ashfall;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Ashfall.Tools
{
    public class EnemySpawn
    {
        public Vector2 position;
        public float patrolLeft;
        public float patrolRight;
    }

    public class LevelBuildResult
    {
        public int width;
        public int height;
        public Vector2 playerSpawn;
        public Vector2 enemySpawn;
        public float enemyPatrolLeft;
        public float enemyPatrolRight;
        public EnemySpawn[] enemies;
        public Vector2 cameraMin;
        public Vector2 cameraMax;
    }

    /// <summary>Paints the ruined keep, hangs the decorations and lays out the camera bounds.</summary>
    public static class AshfallLevel
    {
        private const int W = 100;
        private const int H = 26;

        private static readonly int[,] Platforms =
        {
            // x, y(cell), width  -- one tile thick, top surface = y + 1
            { 7, 5, 5 },
            { 13, 8, 4 },
            { 16, 5, 3 },
            { 19, 8, 5 },
            { 25, 8, 4 },
            { 30, 8, 4 },
            { 34, 3, 2 },
            { 38, 5, 6 },
            { 45, 8, 4 },
            { 50, 5, 5 },
            { 53, 11, 12 },
            { 56, 8, 3 },
            { 60, 5, 4 },
            { 66, 9, 3 },
            { 71, 5, 6 },
            { 78, 8, 5 },
            { 84, 5, 5 },
            { 90, 8, 4 },
        };

        public static LevelBuildResult Build(Transform parent, Transform cameraTransform)
        {
            LevelBuildResult result = new LevelBuildResult
            {
                width = W,
                height = H,
                playerSpawn = new Vector2(7.2f, 3.04f),
                enemySpawn = new Vector2(25f, 3.04f),
                enemyPatrolLeft = 20f,
                enemyPatrolRight = 31f,
                enemies = new[]
                {
                    new EnemySpawn { position = new Vector2(25f, 3.04f), patrolLeft = 20f, patrolRight = 31f },
                    new EnemySpawn { position = new Vector2(45f, 3.04f), patrolLeft = 40f, patrolRight = 48f },
                    new EnemySpawn { position = new Vector2(55f, 3.04f), patrolLeft = 50f, patrolRight = 62f },
                    new EnemySpawn { position = new Vector2(79f, 3.04f), patrolLeft = 72f, patrolRight = 82f },
                    new EnemySpawn { position = new Vector2(89f, 3.04f), patrolLeft = 84f, patrolRight = 94f }
                },
                cameraMin = new Vector2(15f, 8.44f),
                cameraMax = new Vector2(85f, 17.56f)
            };

            BuildBackground(parent, cameraTransform);

            GameObject levelRoot = new GameObject("Dungeon");
            levelRoot.transform.SetParent(parent, false);

            GameObject gridGo = new GameObject("Grid", typeof(Grid));
            gridGo.transform.SetParent(levelRoot.transform, false);
            Grid grid = gridGo.GetComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            int groundLayer = AshfallArt.GetLayerIndex("Ground");
            int platformLayer = AshfallArt.GetLayerIndex("Platform");
            int bgLayer = AshfallArt.GetLayerIndex("Background");

            Tilemap solidMap = CreateTilemap(gridGo.transform, "Solid", 0, groundLayer);
            Tilemap platformMap = CreateTilemap(gridGo.transform, "Platforms", 0, platformLayer);
            Tilemap bgMap = CreateTilemap(gridGo.transform, "BG_Walls", -50, bgLayer);
            Tilemap backDecoMap = CreateTilemap(gridGo.transform, "BackDecor", -45, bgLayer);
            Tilemap decoMap = CreateTilemap(gridGo.transform, "Decor", 4, bgLayer);

            solidMap.gameObject.AddComponent<TilemapCollider2D>();
            platformMap.gameObject.AddComponent<TilemapCollider2D>();

            bool[,] solid = new bool[W, H];
            bool[,] platformCells = new bool[W, H];
            BuildSolidity(solid, platformCells);

            PaintSolid(solidMap, platformMap, solid, platformCells);
            PaintBackground(bgMap, backDecoMap);
            PaintDecor(decoMap, solid);
            BuildTallDecor(levelRoot.transform);

            BuildAtmosphere(parent);
            return result;
        }

        private static Tilemap CreateTilemap(Transform parent, string name, int order, int layer)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer >= 0 ? layer : 0;
            Tilemap map = go.AddComponent<Tilemap>();
            TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = order;
            renderer.mode = TilemapRenderer.Mode.Chunk;
            return map;
        }

        private static void BuildSolidity(bool[,] solid, bool[,] platformCells)
        {
            Fill(solid, 0, 0, W, 3);              // floor
            Clear(solid, 34, 0, 4, 3);             // first pit
            Clear(solid, 66, 0, 3, 3);             // second pit
            Fill(solid, 0, 3, 2, H - 3);           // left wall
            Fill(solid, W - 2, 3, 2, H - 3);       // right wall

            for (int i = 0; i < Platforms.GetLength(0); i++)
            {
                int x = Platforms[i, 0], y = Platforms[i, 1], w = Platforms[i, 2];
                Fill(solid, x, y, w, 1);
                for (int xx = x; xx < x + w; xx++)
                    if (xx >= 0 && xx < W && y >= 0 && y < H) platformCells[xx, y] = true;
            }
        }

        private static void Fill(bool[,] solid, int x, int y, int w, int h)
        {
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (xx >= 0 && xx < W && yy >= 0 && yy < H) solid[xx, yy] = true;
        }

        private static void Clear(bool[,] solid, int x, int y, int w, int h)
        {
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (xx >= 0 && xx < W && yy >= 0 && yy < H) solid[xx, yy] = false;
        }

        private static bool Has(bool[,] solid, int x, int y)
        {
            return x >= 0 && x < W && y >= 0 && y < H && solid[x, y];
        }

        private static int Hash(int x, int y, int salt)
        {
            unchecked
            {
                int h = x * 73856093 ^ y * 19349663 ^ salt * 83492791;
                return h & 0x7fffffff;
            }
        }

        private static void PaintSolid(Tilemap map, Tilemap platformMap, bool[,] solid, bool[,] platformCells)
        {
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    if (!solid[x, y]) continue;
                    bool top = !Has(solid, x, y + 1);
                    bool left = !Has(solid, x - 1, y);
                    bool right = !Has(solid, x + 1, y);
                    string tileName;
                    if (top)
                        tileName = "tile_top_" + (Hash(x, y, 1) % 3);
                    else if (left || right)
                        tileName = "tile_wall_" + (Hash(x, y, 2) % 2);
                    else
                        tileName = (Hash(x, y, 3) % 13 == 0) ? "tile_fill_dark" : "tile_fill_" + (Hash(x, y, 4) % 3);
                    Tile tile = AshfallArt.GetTile(tileName);
                    if (tile != null)
                    {
                        Tilemap target = platformCells[x, y] ? platformMap : map;
                        target.SetTile(new Vector3Int(x, y, 0), tile);
                    }
                }
            }
        }

        private static void PaintBackground(Tilemap map, Tilemap backDeco)
        {
            for (int x = 2; x < W - 2; x++)
            {
                if (x >= 34 && x <= 37) continue; // see through the first pit
                if (x >= 66 && x <= 68) continue; // see through the second pit
                int wallTop = 8 + Hash(x, 0, 13) % 5;
                for (int y = 3; y <= wallTop; y++)
                {
                    if (Hash(x, y, 7) % 29 == 0) continue; // missing bricks
                    Tile tile = AshfallArt.GetTile("tile_bg_" + (Hash(x, y, 8) % 2));
                    if (tile != null) map.SetTile(new Vector3Int(x, y, 0), tile);
                }
                // greenery spilling over the broken wall lip
                if (Hash(x, 1, 17) % 3 == 0) SetDeco(backDeco, x, wallTop + 1, "deco_vines");
                if (Hash(x, 2, 17) % 6 == 0) SetDeco(backDeco, x, wallTop + 2, "deco_vines");
                if (Hash(x, 3, 17) % 13 == 0) SetDeco(backDeco, x, wallTop + 1, "deco_web");
            }
        }

        private static void PaintDecor(Tilemap map, bool[,] solid)
        {
            // vines hanging from platform edges
            for (int i = 0; i < Platforms.GetLength(0); i++)
            {
                int x = Platforms[i, 0], y = Platforms[i, 1], w = Platforms[i, 2];
                SetDeco(map, x, y - 1, "deco_vines");
                SetDeco(map, x + w - 1, y - 1, "deco_vines");
                if (w > 3) SetDeco(map, x + w / 2, y - 1, "deco_vines");
            }

            // rubble on the main floor
            int[] rubble = { 4, 9, 15, 23, 29, 39, 47, 55, 63, 73, 81, 89, 96 };
            foreach (int x in rubble) SetDeco(map, x, 3, "deco_rubble");

            // hanging chains
            int[] chains = { 10, 18, 29, 36, 46, 53, 60, 65, 75, 82, 88, 93 };
            foreach (int x in chains)
                for (int y = 17; y >= 12; y--)
                    SetDeco(map, x, y, "deco_chain");

            // cobwebs in corners
            SetDeco(map, 3, 12, "deco_web");
            SetDeco(map, 96, 11, "deco_web");
            SetDeco(map, 40, 13, "deco_web");

            // little moss tufts under some platforms
            for (int i = 0; i < Platforms.GetLength(0); i += 2)
            {
                int x = Platforms[i, 0] + 1, y = Platforms[i, 1] - 1;
                SetDeco(map, x, y, "deco_vines");
            }
        }

        private static void SetDeco(Tilemap map, int x, int y, string tileName)
        {
            Tile tile = AshfallArt.GetTile(tileName);
            if (tile != null) map.SetTile(new Vector3Int(x, y, 0), tile);
        }

        // ------------------------------------------------------------------ tall props
        private static void BuildTallDecor(Transform root)
        {
            GameObject props = new GameObject("Props");
            props.transform.SetParent(root, false);

            int[] pillars = { 17, 33, 51, 67, 80, 94 };
            foreach (int x in pillars)
            {
                GameObject p = AshfallArt.CreateSpriteObject("Pillar", AshfallArt.LoadSprite("Tiles/deco_pillar.png"),
                    new Vector3(x + 0.5f, 4.5f, 0f), -30, props.transform);
                p.GetComponent<SpriteRenderer>().color = new Color(0.72f, 0.76f, 0.9f, 0.62f);
            }

            int[] banners = { 10, 27, 48, 62, 78, 91 };
            foreach (int x in banners)
            {
                GameObject b = AshfallArt.CreateSpriteObject("Banner", AshfallArt.LoadSprite("Tiles/deco_banner.png"),
                    new Vector3(x + 0.5f, 13.6f, 0f), -22, props.transform);
                b.GetComponent<SpriteRenderer>().color = new Color(0.9f, 0.9f, 0.95f, 0.9f);
            }

            int[] torches = { 5, 12, 24, 42, 50, 62, 72, 86, 95 };
            foreach (int x in torches) BuildTorch(props.transform, x + 0.5f, 8.6f);

            BuildFloorProps(props.transform);
        }

        private static void BuildFloorProps(Transform parent)
        {
            float[] braziers = { 9.5f, 18.5f, 32.5f, 42.5f, 58.5f, 74.5f, 89.5f };
            foreach (float x in braziers) BuildBrazier(parent, x, 3f);

            float[] barrels = { 4.4f, 37.5f, 54.5f, 76.5f, 93f };
            foreach (float x in barrels)
            {
                GameObject go = AshfallArt.CreateSpriteObject("Barrel", AshfallArt.LoadSprite("Tiles/deco_barrel.png"),
                    new Vector3(x, 3.625f, 0f), 6, parent);
                go.GetComponent<SpriteRenderer>().color = new Color(0.9f, 0.88f, 0.86f, 1f);
            }

            float[] crates = { 12f, 46.5f, 81.5f };
            foreach (float x in crates)
            {
                GameObject go = AshfallArt.CreateSpriteObject("Crate", AshfallArt.LoadSprite("Tiles/deco_crate.png"),
                    new Vector3(x, 3.5f, 0f), 6, parent);
                go.GetComponent<SpriteRenderer>().color = new Color(0.9f, 0.88f, 0.86f, 1f);
            }
        }

        private static void BuildBrazier(Transform parent, float x, float floorY)
        {
            GameObject root = new GameObject("Brazier");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, floorY + 0.75f, 0f);

            GameObject glowGo = AshfallArt.CreateSpriteObject("Glow", AshfallArt.LoadSprite("FX/fx_glow.png"),
                new Vector3(x, floorY + 1.3f, 0f), 5, root.transform);
            SpriteRenderer glowSr = glowGo.GetComponent<SpriteRenderer>();
            glowSr.color = new Color(1f, 0.58f, 0.24f, 0.42f);
            glowGo.transform.localScale = Vector3.one * 1.25f;

            GameObject body = AshfallArt.CreateSpriteObject("Bowl", AshfallArt.LoadSprite("Tiles/deco_brazier.png"),
                new Vector3(x, floorY + 0.75f, 0f), 6, root.transform);
            body.transform.localPosition = Vector3.zero;

            GameObject flameGo = new GameObject("Flame");
            flameGo.transform.SetParent(root.transform, false);
            flameGo.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            SpriteRenderer flameSr = flameGo.AddComponent<SpriteRenderer>();
            Sprite[] frames = AshfallArt.LoadSequence("Tiles", "fx_flame_", 3);
            flameSr.sprite = frames[0];
            flameSr.sortingOrder = 7;
            flameSr.color = new Color(1f, 0.9f, 0.72f, 1f);
            SpriteAnimator anim = flameGo.AddComponent<SpriteAnimator>();
            anim.target = flameSr;
            anim.defaultClip = "burn";
            anim.clips = new[]
            {
                new SpriteClip { name = "burn", frames = frames, fps = 10f, loop = true }
            };
            flameGo.transform.localScale = Vector3.one * 0.8f;

            TorchFlicker flicker = root.AddComponent<TorchFlicker>();
            flicker.glow = glowSr;
            flicker.baseAlpha = 0.4f;
        }

        private static void BuildTorch(Transform parent, float x, float y)
        {
            GameObject root = new GameObject("Torch");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, y, 0f);

            GameObject glowGo = AshfallArt.CreateSpriteObject("Glow", AshfallArt.LoadSprite("FX/fx_glow.png"),
                new Vector3(x, y + 0.55f, 0f), 1, root.transform);
            SpriteRenderer glowSr = glowGo.GetComponent<SpriteRenderer>();
            glowSr.color = new Color(1f, 0.62f, 0.26f, 0.36f);
            glowGo.transform.localScale = Vector3.one * 1.45f;

            GameObject torchGo = AshfallArt.CreateSpriteObject("Bracket", AshfallArt.LoadSprite("Tiles/deco_torch.png"),
                new Vector3(x, y, 0f), 2, root.transform);
            torchGo.transform.localPosition = Vector3.zero;

            GameObject flameGo = new GameObject("Flame");
            flameGo.transform.SetParent(root.transform, false);
            flameGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            SpriteRenderer flameSr = flameGo.AddComponent<SpriteRenderer>();
            Sprite[] frames = AshfallArt.LoadSequence("Tiles", "fx_flame_", 3);
            flameSr.sprite = frames[0];
            flameSr.sortingOrder = 4;
            flameSr.color = new Color(1f, 0.9f, 0.72f, 1f);
            SpriteAnimator anim = flameGo.AddComponent<SpriteAnimator>();
            anim.target = flameSr;
            anim.defaultClip = "burn";
            anim.clips = new[]
            {
                new SpriteClip { name = "burn", frames = frames, fps = 10f, loop = true }
            };
            flameGo.transform.localScale = Vector3.one * 0.9f;

            TorchFlicker flicker = root.AddComponent<TorchFlicker>();
            flicker.glow = glowSr;
            flicker.baseAlpha = 0.36f;
        }

        // ------------------------------------------------------------------ background
        private static void BuildBackground(Transform parent, Transform cameraTransform)
        {
            GameObject bg = new GameObject("BackgroundLayers");
            bg.transform.SetParent(parent, false);

            AddBgLayer(bg.transform, "Sky", "Backgrounds/bg_sky.png", new Vector3(50f, 16.875f, 0f), -100,
                new Color(1f, 1f, 1f, 1f), new Vector2(0.025f, 0.02f), cameraTransform);
            AddBgLayer(bg.transform, "FarCastle", "Backgrounds/bg_castle.png", new Vector3(50f, 16.875f, 0f), -90,
                new Color(0.95f, 0.96f, 1f, 0.9f), new Vector2(0.055f, 0.04f), cameraTransform);
            AddBgLayer(bg.transform, "Arches", "Backgrounds/bg_arches.png", new Vector3(50f, 11.25f, 0f), -80,
                new Color(0.9f, 0.92f, 1f, 0.92f), new Vector2(0.12f, 0.07f), cameraTransform);
            AddBgLayer(bg.transform, "Fog", "Backgrounds/bg_fog.png", new Vector3(50f, 8.44f, 0f), -70,
                new Color(0.65f, 0.75f, 0.95f, 0.34f), new Vector2(0.24f, 0.12f), cameraTransform);
            AddBgLayer(bg.transform, "LowMist", "Backgrounds/bg_fog.png", new Vector3(50f, 4.2f, 0f), 8,
                new Color(0.7f, 0.8f, 1f, 0.1f), new Vector2(0.5f, 0.18f), cameraTransform);
        }

        private static void AddBgLayer(Transform parent, string name, string spritePath, Vector3 pos, int order,
            Color color, Vector2 factor, Transform cameraTransform)
        {
            Sprite sprite = AshfallArt.LoadSprite(spritePath);
            if (sprite == null) return;
            GameObject go = AshfallArt.CreateSpriteObject(name, sprite, pos, order, parent);
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            sr.color = color;
            ParallaxLayer pl = go.AddComponent<ParallaxLayer>();
            pl.cameraTransform = cameraTransform;
            pl.factor = factor;
        }

        private static void BuildAtmosphere(Transform parent)
        {
            // A faint color wash behind the gameplay to unify the palette.
            GameObject wash = new GameObject("AmbientWash");
            wash.transform.SetParent(parent, false);
            wash.transform.position = new Vector3(50f, 12f, 0f);
            SpriteRenderer sr = wash.AddComponent<SpriteRenderer>();
            sr.sprite = AshfallArt.LoadSprite("FX/fx_white.png");
            sr.color = new Color(0.12f, 0.16f, 0.28f, 0.10f);
            sr.sortingOrder = -65;
            wash.transform.localScale = new Vector3(130f, 40f, 1f);
        }
    }
}
