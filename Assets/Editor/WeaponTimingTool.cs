using Ashfall;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashfall.Tools
{
    /// <summary>
    /// Editor window for tuning the four normal-attack intervals without code.
    /// Interval is the full time from one attack start to the next attack start.
    /// </summary>
    public class WeaponTimingTool : EditorWindow
    {
        private WeaponTimingSettings settings;
        private PlayerController player;
        private Vector2 scroll;

        private static readonly string[] Names = { "太刀 KATANA", "链刃 CHAIN", "重锤 HAMMER", "弓 BOW" };

        [MenuItem("Tools/Ashfall/Weapon Timings")]
        public static void Open()
        {
            WeaponTimingTool window = GetWindow<WeaponTimingTool>("Ashfall Weapon Timings");
            window.minSize = new Vector2(500f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            LoadSettings();
            FindPlayer();
        }

        private void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<WeaponTimingSettings>(WeaponTimingSettings.AssetPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                    AssetDatabase.CreateFolder("Assets", "Settings");
                settings = CreateInstance<WeaponTimingSettings>();
                settings.ResetToDefaults();
                AssetDatabase.CreateAsset(settings, WeaponTimingSettings.AssetPath);
                AssetDatabase.SaveAssets();
            }
        }

        private void FindPlayer()
        {
            player = FindObjectOfType<PlayerController>();
            if (player == null) player = FindObjectOfType<PlayerController>(true);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("ASHFALL — WEAPON ATTACK TIMINGS", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "“攻击间隔”= 从一次普通攻击开始，到下一次普通攻击可用的完整时间（含攻击动画 + 冷却）。\n" +
                "间隔不能小于该武器攻击动画时长；小于时工具会自动抬到动画时长。\n" +
                "修改后点 Apply，当前场景玩家立即生效；设置会保存到 Assets/Settings/WeaponTiming.asset，重建场景也会保留。",
                MessageType.Info);

            if (player == null) FindPlayer();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(player != null
                    ? $"当前玩家：{player.name}"
                    : "当前场景没有 PlayerController；仍可保存设置供下次构建使用。");
                if (GUILayout.Button("重新查找", GUILayout.Width(82f))) FindPlayer();
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("攻击间隔（秒）", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawRow(0, "太刀", ref settings.katanaAttackInterval, AnimationDuration(0));
            DrawRow(1, "链刃", ref settings.chainAttackInterval, AnimationDuration(1));
            DrawRow(2, "重锤", ref settings.hammerAttackInterval, AnimationDuration(2));
            DrawRow(3, "弓", ref settings.bowAttackInterval, AnimationDuration(3));

            EditorGUILayout.Space(10f);
            DrawTimeline();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("应用到当前玩家", GUILayout.Height(30f)))
                    ApplyToPlayer(false);
                if (GUILayout.Button("应用并保存场景", GUILayout.Height(30f)))
                    ApplyToPlayer(true);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("从当前玩家读取"))
                {
                    ReadFromPlayer();
                    AssetDatabase.SaveAssets();
                }
                if (GUILayout.Button("保存设置"))
                {
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }
                if (GUILayout.Button("恢复默认"))
                {
                    if (EditorUtility.DisplayDialog("恢复默认攻击间隔", "确定要恢复四把武器的默认间隔吗？", "恢复", "取消"))
                    {
                        settings.ResetToDefaults();
                        EditorUtility.SetDirty(settings);
                        AssetDatabase.SaveAssets();
                        ApplyToPlayer(false);
                    }
                }
            }
        }

        private void DrawRow(int index, string label, ref float interval, float animation)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"{label} / {Names[index]}", GUILayout.Width(155f));
                    interval = EditorGUILayout.FloatField(interval, GUILayout.Width(80f));
                    EditorGUILayout.LabelField("秒", GUILayout.Width(22f));
                    float min = Mathf.Max(0.05f, animation);
                    if (interval < min)
                    {
                        interval = min;
                        EditorGUILayout.LabelField($"(最小 {min:0.00}s)", EditorStyles.miniLabel);
                    }
                    else
                    {
                        EditorGUILayout.LabelField($"动画 {animation:0.00}s / 冷却 {Mathf.Max(0f, interval - animation):0.00}s",
                            EditorStyles.miniLabel);
                    }
                }
                Rect bar = GUILayoutUtility.GetRect(10f, 8f, GUILayout.ExpandWidth(true));
                float max = Mathf.Max(0.1f, Mathf.Max(Mathf.Max(settings.katanaAttackInterval, settings.chainAttackInterval),
                    Mathf.Max(settings.hammerAttackInterval, settings.bowAttackInterval)));
                EditorGUI.DrawRect(bar, new Color(0.22f, 0.24f, 0.3f));
                float attackW = bar.width * Mathf.Clamp01(animation / max);
                float cooldownW = bar.width * Mathf.Clamp01(Mathf.Max(0f, interval - animation) / max);
                EditorGUI.DrawRect(new Rect(bar.x, bar.y, attackW, bar.height), new Color(0.9f, 0.28f, 0.28f, 0.9f));
                EditorGUI.DrawRect(new Rect(bar.x + attackW, bar.y, cooldownW, bar.height), new Color(0.3f, 0.62f, 1f, 0.9f));
            }
        }

        private float AnimationDuration(int weapon)
        {
            if (player == null) return weapon == 2 ? 0.72f : weapon == 1 ? 0.62f : 0.34f;
            switch (weapon)
            {
                case 1: return player.chainAttackDuration;
                case 2: return player.hammerAttackDuration;
                default: return player.attackDuration;
            }
        }

        private void DrawTimeline()
        {
            EditorGUILayout.LabelField("时间条：红色=攻击动画，蓝色=冷却，总长=攻击间隔", EditorStyles.miniLabel);
        }

        private void ApplyToPlayer(bool saveScene)
        {
            Normalize();
            if (player == null) FindPlayer();
            if (player != null)
            {
                player.katanaAttackInterval = settings.katanaAttackInterval;
                player.chainAttackInterval = settings.chainAttackInterval;
                player.hammerAttackInterval = settings.hammerAttackInterval;
                player.bowAttackInterval = settings.bowAttackInterval;
                EditorUtility.SetDirty(player);
                if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            }

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            if (saveScene && !Application.isPlaying)
            {
                EditorSceneManager.SaveOpenScenes();
                Debug.Log("[Ashfall] Weapon timings applied and scene saved.");
            }
            else
            {
                Debug.Log("[Ashfall] Weapon timings applied. Settings saved to " + WeaponTimingSettings.AssetPath);
            }
        }

        private void Normalize()
        {
            settings.katanaAttackInterval = Mathf.Max(AnimationDuration(0), settings.katanaAttackInterval);
            settings.chainAttackInterval = Mathf.Max(AnimationDuration(1), settings.chainAttackInterval);
            settings.hammerAttackInterval = Mathf.Max(AnimationDuration(2), settings.hammerAttackInterval);
            settings.bowAttackInterval = Mathf.Max(AnimationDuration(3), settings.bowAttackInterval);
            EditorUtility.SetDirty(settings);
        }

        private void ReadFromPlayer()
        {
            FindPlayer();
            if (player == null) return;
            settings.katanaAttackInterval = player.katanaAttackInterval;
            settings.chainAttackInterval = player.chainAttackInterval;
            settings.hammerAttackInterval = player.hammerAttackInterval;
            settings.bowAttackInterval = player.bowAttackInterval;
            EditorUtility.SetDirty(settings);
            Repaint();
        }
    }
}
