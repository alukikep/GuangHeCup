using Ashfall;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashfall.Tools
{
    /// <summary>
    /// Editor window for tweaking the Ashfall HUD layout without touching code.
    /// Positions are anchored coordinates on the 480x270 reference canvas.
    /// </summary>
    public class HudLayoutTool : EditorWindow
    {
        private HudLayoutSettings settings;
        private HUDController hud;
        private Vector2 scroll;

        [MenuItem("Tools/Ashfall/HUD Layout")]
        public static void Open()
        {
            HudLayoutTool window = GetWindow<HudLayoutTool>("Ashfall HUD Layout");
            window.minSize = new Vector2(460f, 560f);
            window.Show();
        }

        private void OnEnable()
        {
            LoadSettings();
            FindHud();
        }

        private void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<HudLayoutSettings>(HudLayoutSettings.AssetPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                    AssetDatabase.CreateFolder("Assets", "Settings");
                settings = CreateInstance<HudLayoutSettings>();
                settings.ResetToDefaults();
                AssetDatabase.CreateAsset(settings, HudLayoutSettings.AssetPath);
                AssetDatabase.SaveAssets();
            }
        }

        private void FindHud()
        {
            hud = FindObjectOfType<HUDController>();
            if (hud == null)
            {
                HUDController[] all = Resources.FindObjectsOfTypeAll<HUDController>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].gameObject.scene.IsValid())
                    {
                        hud = all[i];
                        break;
                    }
                }
            }
        }

        private Transform Find(string name)
        {
            if (hud == null) return null;
            return hud.transform.Find(name);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("ASHFALL — HUD LAYOUT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "参考分辨率 480×270。修改数值后点“应用到场景”即可实时看到位置；" +
                "设置会同时保存到 Assets/Settings/HudLayout.asset，重新构建场景时也会保留。\n" +
                "攻击键和防守键在开启 Symmetric 时保持左右对称；轮盘默认跟随攻击键中心。",
                MessageType.Info);

            if (hud == null) FindHud();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(hud != null
                    ? $"当前 HUD：{hud.name}"
                    : "当前场景没有找到 HUDController，请先打开 Ashfall 场景。");
                if (GUILayout.Button("重新查找", GUILayout.Width(82f))) FindHud();
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("按键位置", EditorStyles.boldLabel);
            settings.attackButtonPosition = EditorGUILayout.Vector2Field("攻击键 (左对齐 x,y)", settings.attackButtonPosition);
            settings.weaponSwitchPosition = EditorGUILayout.Vector2Field("F 切换键 (左对齐 x,y)", settings.weaponSwitchPosition);

            EditorGUILayout.Space(4f);
            settings.linkAttackDefense = EditorGUILayout.ToggleLeft("攻击/防守左右对称", settings.linkAttackDefense);
            if (settings.linkAttackDefense)
            {
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.Vector2Field("防守键 (自动镜像 X)", settings.ResolvedDefense());
                EditorGUI.EndDisabledGroup();
                settings.defenseButtonPosition.y = EditorGUILayout.FloatField("防守键 Y", settings.defenseButtonPosition.y);
            }
            else
            {
                settings.defenseButtonPosition = EditorGUILayout.Vector2Field("防守键 (右对齐 x 为负)", settings.defenseButtonPosition);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("武器轮盘", EditorStyles.boldLabel);
            settings.wheelFollowsAttack = EditorGUILayout.ToggleLeft("轮盘中心跟随攻击键", settings.wheelFollowsAttack);
            if (settings.wheelFollowsAttack)
            {
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.Vector2Field("轮盘中心 (自动)", settings.ResolvedWheel());
                EditorGUI.EndDisabledGroup();
            }
            else
            {
                settings.weaponWheelPosition = EditorGUILayout.Vector2Field("轮盘中心", settings.weaponWheelPosition);
            }

            if (EditorGUI.EndChangeCheck())
            {
                if (settings.linkAttackDefense)
                    settings.defenseButtonPosition.x = -settings.attackButtonPosition.x;
                if (settings.wheelFollowsAttack)
                    settings.weaponWheelPosition = settings.ResolvedWheel();
                EditorUtility.SetDirty(settings);
            }

            EditorGUILayout.Space(10f);
            DrawPreview();

            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("应用到场景", GUILayout.Height(30f)))
                    ApplyToScene(false);
                if (GUILayout.Button("应用并保存场景", GUILayout.Height(30f)))
                    ApplyToScene(true);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("从当前场景读取"))
                {
                    ReadFromScene();
                    AssetDatabase.SaveAssets();
                }
                if (GUILayout.Button("保存布局设置"))
                {
                    AssetDatabase.SaveAssets();
                    EditorUtility.SetDirty(settings);
                }
                if (GUILayout.Button("恢复默认"))
                {
                    if (EditorUtility.DisplayDialog("恢复默认 HUD 布局", "确定要恢复默认位置吗？", "恢复", "取消"))
                    {
                        settings.ResetToDefaults();
                        EditorUtility.SetDirty(settings);
                        AssetDatabase.SaveAssets();
                        ApplyToScene(false);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawPreview()
        {
            const float canvasW = 480f;
            const float canvasH = 270f;
            float width = Mathf.Max(220f, position.width - 34f);
            float height = width * canvasH / canvasW;
            Rect outer = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
            GUI.Box(outer, GUIContent.none);
            GUI.BeginClip(outer);
            float sx = outer.width / canvasW;
            float sy = outer.height / canvasH;

            DrawButton(settings.attackButtonPosition, new Vector2(44f, 44f), new Color(0.9f, 0.2f, 0.2f, 0.85f), "ATK", sx, sy, canvasH);
            Vector2 defense = settings.ResolvedDefense();
            DrawRightButton(defense, new Vector2(44f, 44f), new Color(0.25f, 0.55f, 1f, 0.85f), "DEF", sx, sy, canvasH, canvasW);
            DrawButton(settings.weaponSwitchPosition, new Vector2(30f, 30f), new Color(1f, 0.78f, 0.3f, 0.85f), "F", sx, sy, canvasH);

            Vector2 wheel = settings.ResolvedWheel();
            float wheelLeft = (wheel.x - 48f) * sx;
            float wheelTop = (canvasH - wheel.y - 48f) * sy;
            Handles.BeginGUI();
            Handles.color = new Color(0.9f, 0.95f, 1f, 0.85f);
            Handles.DrawWireDisc(new Vector3(wheelLeft + 48f * sx, wheelTop + 48f * sy, 0f), Vector3.forward, 48f * sx);
            Handles.color = new Color(1f, 0.82f, 0.42f, 0.9f);
            Handles.DrawLine(new Vector3(wheel.x * sx, (canvasH - wheel.y) * sy, 0f),
                new Vector3((wheel.x + 34f) * sx, (canvasH - wheel.y) * sy, 0f));
            Handles.EndGUI();

            GUI.Label(new Rect(4f, 2f, 200f, 18f), "480×270 参考预览", EditorStyles.miniLabel);
            GUI.EndClip();
        }

        private void DrawButton(Vector2 anchored, Vector2 size, Color color, string label,
            float sx, float sy, float canvasH)
        {
            float x = anchored.x * sx;
            float y = (canvasH - anchored.y - size.y) * sy;
            Rect r = new Rect(x, y, size.x * sx, size.y * sy);
            EditorGUI.DrawRect(r, color);
            GUI.Label(r, label, EditorStyles.centeredGreyMiniLabel);
        }

        private void DrawRightButton(Vector2 anchored, Vector2 size, Color color, string label,
            float sx, float sy, float canvasH, float canvasW)
        {
            float right = canvasW + anchored.x;
            float x = (right - size.x) * sx;
            float y = (canvasH - anchored.y - size.y) * sy;
            Rect r = new Rect(x, y, size.x * sx, size.y * sy);
            EditorGUI.DrawRect(r, color);
            GUI.Label(r, label, EditorStyles.centeredGreyMiniLabel);
        }

        private void ApplyToScene(bool saveScene)
        {
            FindHud();
            if (hud == null && !saveScene)
            {
                EditorUtility.DisplayDialog("HUD Layout", "当前场景没有 HUDController。请先打开 Ashfall 场景或进入 Play Mode。", "确定");
                return;
            }

            if (settings.linkAttackDefense)
                settings.defenseButtonPosition.x = -settings.attackButtonPosition.x;
            if (settings.wheelFollowsAttack)
                settings.weaponWheelPosition = settings.ResolvedWheel();

            if (hud != null)
            {
                Transform attack = Find("AttackButton");
                Transform defense = Find("DefenseButton");
                Transform sw = Find("WeaponSwitchButton");
                Transform wheel = Find("WeaponWheel");
                if (attack != null) ((RectTransform)attack).anchoredPosition = settings.attackButtonPosition;
                if (defense != null) ((RectTransform)defense).anchoredPosition = settings.ResolvedDefense();
                if (sw != null) ((RectTransform)sw).anchoredPosition = settings.weaponSwitchPosition;
                if (wheel != null) ((RectTransform)wheel).anchoredPosition = settings.ResolvedWheel();

                EditorUtility.SetDirty(hud);
                if (!Application.isPlaying)
                    EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            }

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            if (saveScene && !Application.isPlaying)
            {
                EditorSceneManager.SaveOpenScenes();
                Debug.Log("[Ashfall] HUD layout applied and scene saved.");
            }
            else
            {
                Debug.Log("[Ashfall] HUD layout applied. Settings saved to " + HudLayoutSettings.AssetPath);
            }
        }

        private void ReadFromScene()
        {
            FindHud();
            if (hud == null) return;
            Transform attack = Find("AttackButton");
            Transform defense = Find("DefenseButton");
            Transform sw = Find("WeaponSwitchButton");
            Transform wheel = Find("WeaponWheel");
            if (attack != null) settings.attackButtonPosition = ((RectTransform)attack).anchoredPosition;
            if (defense != null) settings.defenseButtonPosition = ((RectTransform)defense).anchoredPosition;
            if (sw != null) settings.weaponSwitchPosition = ((RectTransform)sw).anchoredPosition;
            if (wheel != null) settings.weaponWheelPosition = ((RectTransform)wheel).anchoredPosition;
            EditorUtility.SetDirty(settings);
            Repaint();
        }
    }
}
