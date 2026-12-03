using System.Collections.Generic;
using System.IO;
using Ashfall;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

namespace Ashfall.Tools
{
    /// <summary>
    /// One-click builder for the Ashfall prototype. Creates every asset, prefab, tile and
    /// scene object so the project can be regenerated deterministically.
    /// </summary>
    public static class AshfallBuilder
    {
        public const string ScenePath = "Assets/Scenes/Ashfall.unity";
        private const string SceneFolder = "Assets/Scenes";

        [MenuItem("Tools/Ashfall/Build Game Scene")]
        public static void BuildGameScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Ashfall", "Exit Play Mode before building the scene.", "OK");
                return;
            }

            PlayerSettings.runInBackground = true;
            AssetDatabase.Refresh();
            AshfallArt.EnsureLayers();
            AshfallArt.ConfigureImporters();
            AshfallArt.CreateTiles();
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveOpenScenes())
            {
                Debug.LogWarning("[Ashfall] Aborted: open scenes could not be saved.");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AshfallArt.EnsureFolder(SceneFolder);

            // ---- camera first (background layers need its transform)
            GameObject cameraGo = BuildCamera(out CameraFollow cameraFollow, out PixelPerfectCamera pixelPerfect);
            Transform cameraTransform = cameraGo.transform;

            // ---- world
            LevelBuildResult level = AshfallLevel.Build(null, cameraTransform);

            // ---- actors
            GameObject playerGo = AshfallFactory.CreatePlayer(level.playerSpawn);
            // Build the Warden prefab once, then instantiate the remaining four.
            List<EnemyWarden> wardens = new List<EnemyWarden>();
            EnemySpawn firstSpawn = level.enemies[0];
            GameObject baseWardenGo = AshfallFactory.CreateWarden(firstSpawn.position, firstSpawn.patrolLeft, firstSpawn.patrolRight);
            wardens.Add(baseWardenGo.GetComponent<EnemyWarden>());
            for (int i = 1; i < level.enemies.Length; i++)
            {
                EnemySpawn spawn = level.enemies[i];
                GameObject wardenGo = Object.Instantiate(baseWardenGo);
                wardenGo.name = "Warden " + (i + 1);
                wardenGo.transform.position = new Vector3(spawn.position.x, spawn.position.y, 0f);
                EnemyWarden extra = wardenGo.GetComponent<EnemyWarden>();
                extra.patrolLeft = spawn.patrolLeft;
                extra.patrolRight = spawn.patrolRight;
                wardens.Add(extra);
            }
            PlayerController player = playerGo.GetComponent<PlayerController>();
            EnemyWarden warden = wardens.Count > 0 ? wardens[0] : null;

            cameraFollow.target = playerGo.transform;
            cameraFollow.boundsMin = level.cameraMin;
            cameraFollow.boundsMax = level.cameraMax;
            cameraFollow.SnapToTarget();

            // ---- HUD
            HUDController hud = AshfallFactory.BuildHud(player);

            // ---- game loop glue
            GameObject gmGo = new GameObject("GameManager");
            GameManager gm = gmGo.AddComponent<GameManager>();
            gm.player = player;
            gm.enemy = warden;
            gm.enemies = wardens.ToArray();
            gm.cameraFollow = cameraFollow;
            gm.hud = hud;

            CombatStanceManager stance = gmGo.AddComponent<CombatStanceManager>();
            stance.player = player;

            // ---- atmosphere
            AmbientDust dust = cameraGo.AddComponent<AmbientDust>();
            dust.dustSprite = AshfallArt.LoadSprite("FX/fx_dust.png");
            dust.sortingOrder = 28;

            // ---- scene settings
            RenderSettings.ambientLight = new Color(0.35f, 0.38f, 0.5f);
            RenderSettings.fog = false;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[Ashfall] Failed to save scene " + ScenePath);
                return;
            }

            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Ashfall] Build complete. Player at {level.playerSpawn}, {wardens.Count} Wardens, radius {(warden != null ? warden.DetectionRadius : 0f)}, aggro loss {(warden != null ? warden.AggroLoseTime : 0f)}s.");
        }

        private static GameObject BuildCamera(out CameraFollow follow, out PixelPerfectCamera pixelPerfect)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.4375f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.025f, 0.04f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            go.transform.position = new Vector3(15f, 9.7f, -10f);
            go.AddComponent<AudioListener>();

            pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = 16;
            pixelPerfect.refResolutionX = 480;
            pixelPerfect.refResolutionY = 270;
            pixelPerfect.upscaleRT = true;
            pixelPerfect.pixelSnapping = true;
            pixelPerfect.cropFrameX = false;
            pixelPerfect.cropFrameY = false;

            follow = go.AddComponent<CameraFollow>();
            follow.offset = new Vector2(0f, 1.15f);
            follow.smoothTime = 0.13f;
            follow.boundsMin = new Vector2(15f, 8.44f);
            follow.boundsMax = new Vector2(85f, 17.56f);
            return go;
        }

        private static void AddSceneToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath) { scenes[i].enabled = true; found = true; break; }
            }
            if (!found) scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        [MenuItem("Tools/Ashfall/Open Game Scene")]
        public static void OpenGameScene()
        {
            if (!File.Exists(ScenePath)) { Debug.LogWarning("[Ashfall] Build the scene first."); return; }
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Ashfall/Capture Screenshot")]
        public static void CaptureScreenshot()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Ashfall] Enter Play Mode before capturing.");
                return;
            }
            Directory.CreateDirectory("Screenshots");
            string file = "Screenshots/ashfall_" + System.DateTime.Now.ToString("HHmmss") + ".png";
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[Ashfall] Screenshot -> " + file);
        }
    }
}
