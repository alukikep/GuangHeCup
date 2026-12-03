using Ashfall;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ashfall.Tools
{
    /// <summary>Builds the player/warden prefabs and the entire pixel HUD.</summary>
    public static class AshfallFactory
    {
        public const string PrefabRoot = "Assets/Prefabs";
        public const string PlayerPrefabPath = PrefabRoot + "/Player.prefab";
        public const string WardenPrefabPath = PrefabRoot + "/Warden.prefab";

        // ------------------------------------------------------------------ prefabs
        public static GameObject CreatePlayer(Vector2 spawn)
        {
            AshfallArt.EnsureFolder(PrefabRoot);
            PhysicsMaterial2D mat = AshfallArt.EnsureNoFrictionMaterial();

            GameObject go = new GameObject("Player");
            go.layer = AshfallArt.GetLayerIndex("Player");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AshfallArt.LoadSprite("Player/p_idle_0.png");
            sr.sortingOrder = 20;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.45f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            CapsuleCollider2D col = go.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.68f, 1.7f);
            col.offset = new Vector2(0f, 0.85f);
            col.sharedMaterial = mat;

            SpriteAnimator anim = go.AddComponent<SpriteAnimator>();
            anim.target = sr;
            anim.defaultClip = "idle";
            Sprite[] hammerSpinFrames = new Sprite[13];
            for (int i = 0; i < 13; i++)
                hammerSpinFrames[i] = AshfallArt.LoadSprite($"Player/p_hammer_spin_{i:00}.png");
            anim.clips = new[]
            {
                Clip("idle", AshfallArt.LoadSequence("Player", "p_idle_", 4), 6f, true),
                Clip("run", AshfallArt.LoadSequence("Player", "p_run_", 6), 12f, true),
                Clip("jump", AshfallArt.LoadSequence("Player", "p_jump_", 2), 8f, true),
                Clip("fall", AshfallArt.LoadSequence("Player", "p_fall_", 2), 6f, true),
                Clip("attack", AshfallArt.LoadSequence("Player", "p_attack_", 4), 14f, false),
                Clip("katana_attack", AshfallArt.LoadSequence("Player", "p_katana_swing_", 6), 18f, false),
                Clip("katana_run", AshfallArt.LoadSequence("Player", "p_katana_run_", 6), 12f, true),
                Clip("katana_idle", new[] { AshfallArt.LoadSprite("Player/p_katana_run_0.png") }, 1f, true),
                Clip("hammer_spin", hammerSpinFrames, 18f, false),
                Clip("hammer_attack", AshfallArt.LoadSequence("Player", "p_hammer_attack_", 8), 12f, false),
                Clip("chain_special", AshfallArt.LoadSequence("Player", "p_chain_special_", 10), 14f, false),
                Clip("chain_attack", AshfallArt.LoadSequence("Player", "p_chain_attack_", 8), 14f, false),
                Clip("chain_idle", AshfallArt.LoadSequence("Player", "p_chain_idle_", 4), 6f, true),
                Clip("chain_run", AshfallArt.LoadSequence("Player", "p_chain_run_", 6), 12f, true),
                Clip("hurt", AshfallArt.LoadSequence("Player", "p_hurt_", 1), 1f, false),
            };

            PlayerController controller = go.AddComponent<PlayerController>();
            controller.animator = anim;
            controller.spriteRenderer = sr;
            controller.slashSprite = AshfallArt.LoadSprite("FX/fx_slash.png");
            controller.sparkSprite = AshfallArt.LoadSprite("FX/fx_spark.png");
            controller.dustSprite = AshfallArt.LoadSprite("FX/fx_dust.png");
            controller.blockGlowSprite = AshfallArt.LoadSprite("FX/fx_glow.png");
            controller.arrowSprite = AshfallArt.LoadSprite("FX/fx_arrow.png");
            controller.shockwaveSprite = AshfallArt.LoadSprite("FX/fx_shockwave.png");
            controller.spawnPoint = spawn;
            controller.bowAttackIntervalMultiplier = 3.75f;
            WeaponTimingSettings timings = AssetDatabase.LoadAssetAtPath<WeaponTimingSettings>(WeaponTimingSettings.AssetPath);
            if (timings != null)
            {
                controller.katanaAttackInterval = timings.katanaAttackInterval;
                controller.chainAttackInterval = timings.chainAttackInterval;
                controller.hammerAttackInterval = timings.hammerAttackInterval;
                controller.bowAttackInterval = timings.bowAttackInterval;
            }

            GameObject shieldGo = new GameObject("Shield");
            shieldGo.transform.SetParent(go.transform, false);
            shieldGo.transform.localPosition = new Vector3(0.44f, 1.0f, 0f);
            SpriteRenderer shieldSr = shieldGo.AddComponent<SpriteRenderer>();
            shieldSr.sprite = AshfallArt.LoadSprite("FX/player_shield.png");
            shieldSr.sortingOrder = 22;
            shieldSr.enabled = false;
            controller.shieldRenderer = shieldSr;

            GameObject heldGo = new GameObject("HeldWeapon");
            heldGo.transform.SetParent(go.transform, false);
            heldGo.transform.localPosition = new Vector3(1.18f, 1.22f, 0f);
            heldGo.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            SpriteRenderer heldSr = heldGo.AddComponent<SpriteRenderer>();
            heldSr.sortingOrder = 21;
            heldSr.enabled = false;
            controller.heldWeaponRenderer = heldSr;
            controller.heldHammerSprite = AshfallArt.LoadSprite("FX/weapon_hammer.png");
            controller.heldBowSprite = AshfallArt.LoadSprite("FX/weapon_bow.png");
            controller.katanaPoseSprite = AshfallArt.LoadSprite("Player/p_katana_run_3.png");
            controller.katanaSlashFrames = AshfallArt.LoadSequence("FX", "k_slash_", 6);

            AddShadow(go.transform, "PlayerShadow", true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PlayerPrefabPath);
            Object.DestroyImmediate(go);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(spawn.x, spawn.y, 0f);
            PlayerController pc = instance.GetComponent<PlayerController>();
            pc.spawnPoint = spawn;
            return instance;
        }

        public static GameObject CreateWarden(Vector2 pos, float patrolLeft, float patrolRight)
        {
            AshfallArt.EnsureFolder(PrefabRoot);
            PhysicsMaterial2D mat = AshfallArt.EnsureNoFrictionMaterial();

            GameObject go = new GameObject("Warden");
            go.layer = AshfallArt.GetLayerIndex("Enemy");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AshfallArt.LoadSprite("Enemy/e_idle_0.png");
            sr.sortingOrder = 19;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3.1f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.92f, 2.2f);
            col.offset = new Vector2(0f, 1.1f);
            col.sharedMaterial = mat;

            SpriteAnimator anim = go.AddComponent<SpriteAnimator>();
            anim.target = sr;
            anim.defaultClip = "idle";
            Sprite[] hammerSpinFrames = new Sprite[13];
            for (int i = 0; i < 13; i++)
                hammerSpinFrames[i] = AshfallArt.LoadSprite($"Player/p_hammer_spin_{i:00}.png");
            anim.clips = new[]
            {
                Clip("idle", AshfallArt.LoadSequence("Enemy", "e_idle_", 4), 5f, true),
                Clip("walk", AshfallArt.LoadSequence("Enemy", "e_walk_", 6), 9f, true),
                Clip("alert", AshfallArt.LoadSequence("Enemy", "e_alert_", 2), 8f, true),
                Clip("attack", AshfallArt.LoadSequence("Enemy", "e_attack_", 3), 8f, false),
                Clip("hurt", AshfallArt.LoadSequence("Enemy", "e_hurt_", 1), 1f, false),
                Clip("death", AshfallArt.LoadSequence("Enemy", "e_death_", 2), 4f, false),
            };

            EnemyWarden warden = go.AddComponent<EnemyWarden>();
            warden.animator = anim;
            warden.spriteRenderer = sr;
            warden.alertIconSprite = AshfallArt.LoadSprite("FX/fx_alert.png");
            warden.questionIconSprite = AshfallArt.LoadSprite("FX/fx_question.png");
            warden.whiteSprite = AshfallArt.LoadSprite("FX/fx_white.png");
            warden.sparkSprite = AshfallArt.LoadSprite("FX/fx_spark.png");
            warden.dustSprite = AshfallArt.LoadSprite("FX/fx_dust.png");
            warden.patrolLeft = patrolLeft;
            warden.patrolRight = patrolRight;

            AddShadow(go.transform, "WardenShadow");

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, WardenPrefabPath);
            Object.DestroyImmediate(go);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(pos.x, pos.y, 0f);
            EnemyWarden w = instance.GetComponent<EnemyWarden>();
            w.patrolLeft = patrolLeft;
            w.patrolRight = patrolRight;
            return instance;
        }

        private static SpriteClip Clip(string name, Sprite[] frames, float fps, bool loop)
        {
            return new SpriteClip { name = name, frames = frames, fps = fps, loop = loop };
        }

        private static void AddShadow(Transform owner, string shadowName, bool includePlatforms = false)
        {
            GameObject shadowGo = new GameObject(shadowName);
            shadowGo.transform.SetParent(owner, false);
            shadowGo.transform.localPosition = Vector3.zero;
            shadowGo.transform.localScale = new Vector3(1f, 0.58f, 1f);
            SpriteRenderer sr = shadowGo.AddComponent<SpriteRenderer>();
            sr.sprite = AshfallArt.LoadSprite("FX/fx_shadow.png");
            sr.sortingOrder = 15;
            sr.color = new Color(1f, 1f, 1f, 0.55f);

            ActorShadow shadow = owner.gameObject.AddComponent<ActorShadow>();
            shadow.actor = owner;
            shadow.shadow = sr;
            int mask = 1 << AshfallArt.GetLayerIndex("Ground");
            if (includePlatforms) mask |= 1 << AshfallArt.GetLayerIndex("Platform");
            shadow.groundMask = mask;
            shadow.maxDistance = 9f;
        }

        // ------------------------------------------------------------------ HUD
        public static HUDController BuildHud(PlayerController player)
        {
            Texture2D font = AssetDatabase.LoadAssetAtPath<Texture2D>(AshfallArt.ArtRoot + "/UI/pixel_font.png");
            Sprite panelSprite = AshfallArt.LoadSprite("UI/ui_panel.png");
            Sprite whiteSprite = AshfallArt.LoadSprite("FX/fx_white.png");
            Sprite vignetteSprite = AshfallArt.LoadSprite("UI/ui_vignette.png");
            Sprite keyCircle = AshfallArt.LoadSprite("UI/ui_key_circle.png");
            Sprite katanaGlyph = AshfallArt.LoadSprite("UI/ui_icon_katana.png");
            Sprite chainGlyph = AshfallArt.LoadSprite("UI/ui_icon_chain.png");
            Sprite hammerGlyph = AshfallArt.LoadSprite("UI/ui_icon_hammer.png");
            Sprite bowGlyph = AshfallArt.LoadSprite("UI/ui_icon_bow.png");
            Sprite shieldGlyph = AshfallArt.LoadSprite("UI/ui_icon_shield.png");
            Sprite wheelRing = AshfallArt.LoadSprite("UI/ui_weapon_wheel_ring.png");
            Sprite swapGlyph = AshfallArt.LoadSprite("UI/ui_icon_swap.png");

            HudLayoutSettings layout = AssetDatabase.LoadAssetAtPath<HudLayoutSettings>(HudLayoutSettings.AssetPath);
            Vector2 attackPos = layout != null ? layout.attackButtonPosition : new Vector2(138f, 40f);
            Vector2 defensePos = layout != null ? layout.ResolvedDefense() : new Vector2(-138f, 40f);
            Vector2 switchPos = layout != null ? layout.weaponSwitchPosition : new Vector2(75f, 47f);
            Vector2 wheelPos = layout != null ? layout.ResolvedWheel() : new Vector2(160f, 62f);
            Sprite glowSprite = AshfallArt.LoadSprite("FX/fx_glow.png");
            if (font == null) Debug.LogError("[Ashfall] Pixel font missing!");

            // ---- tint wash (over gameplay, below HUD)
            GameObject tintCanvasGo = CreateCanvas("ScreenTint", 40);
            Image tint = CreateFullscreenImage(tintCanvasGo.transform, "Tint", whiteSprite, new Color(0.06f, 0.1f, 0.2f, 0.12f));
            tint.raycastTarget = false;

            // ---- vignette
            GameObject vignetteCanvasGo = CreateCanvas("Vignette", 60);
            Image vignette = CreateFullscreenImage(vignetteCanvasGo.transform, "Vignette", vignetteSprite, new Color(1f, 1f, 1f, 0.9f));
            vignette.raycastTarget = false;

            // ---- HUD
            GameObject hudCanvasGo = CreateCanvas("HUD", 100);
            HUDController hud = hudCanvasGo.AddComponent<HUDController>();
            hud.player = player;

            // ---- U-shaped stance bands (left = attack, right = defense)
            Sprite attackEdgeSprite = AshfallArt.LoadSprite("UI/ui_edge_attack.png");
            Sprite defenseEdgeSprite = AshfallArt.LoadSprite("UI/ui_edge_defense.png");
            Image attackEdgeBase = CreateFullscreenImage(hudCanvasGo.transform, "AttackEdgeBase", attackEdgeSprite,
                new Color(1f, 0.48f, 0.43f, 0.55f));
            attackEdgeBase.raycastTarget = false;
            Image attackEdgeFill = CreateFullscreenImage(hudCanvasGo.transform, "AttackEdgeFill", attackEdgeSprite,
                new Color(1f, 0.09f, 0.08f, 0.95f));
            attackEdgeFill.raycastTarget = false;
            attackEdgeFill.type = Image.Type.Filled;
            attackEdgeFill.fillMethod = Image.FillMethod.Radial360;
            attackEdgeFill.fillOrigin = (int)Image.Origin360.Top;
            attackEdgeFill.fillClockwise = false;
            attackEdgeFill.fillAmount = 0.5f;
            Image defenseEdgeBase = CreateFullscreenImage(hudCanvasGo.transform, "DefenseEdgeBase", defenseEdgeSprite,
                new Color(0.55f, 0.86f, 1f, 0.55f));
            defenseEdgeBase.raycastTarget = false;
            Image defenseEdgeFill = CreateFullscreenImage(hudCanvasGo.transform, "DefenseEdgeFill", defenseEdgeSprite,
                new Color(0.08f, 0.3f, 0.8f, 0.95f));
            defenseEdgeFill.raycastTarget = false;
            defenseEdgeFill.type = Image.Type.Filled;
            defenseEdgeFill.fillMethod = Image.FillMethod.Radial360;
            defenseEdgeFill.fillOrigin = (int)Image.Origin360.Top;
            defenseEdgeFill.fillClockwise = true;
            defenseEdgeFill.fillAmount = 0f;
            attackEdgeBase.enabled = false;
            attackEdgeFill.enabled = false;
            defenseEdgeBase.enabled = false;
            defenseEdgeFill.enabled = false;

            // ---- stance transition overlay: 12 frames @ 24fps = 0.5s
            const int transitionFrameCount = 12;
            Sprite[] attackToDefenseFrames = new Sprite[transitionFrameCount];
            Sprite[] defenseToAttackFrames = new Sprite[transitionFrameCount];
            for (int i = 0; i < transitionFrameCount; i++)
            {
                attackToDefenseFrames[i] = AshfallArt.LoadSprite($"UI/transition_atk_def_{i:00}.png");
                defenseToAttackFrames[i] = AshfallArt.LoadSprite($"UI/transition_def_atk_{i:00}.png");
            }
            Image stanceTransition = CreateFullscreenImage(hudCanvasGo.transform, "StanceTransition",
                attackToDefenseFrames[0], Color.white);
            stanceTransition.raycastTarget = false;
            stanceTransition.enabled = false;

            // ---- vitals (top-left)
            RectTransform vitals = NewRect("Vitals", hudCanvasGo.transform);
            Place(vitals, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(154f, 48f));
            vitals.localScale = new Vector3(0.7f, 0.7f, 1f);
            Image vitalsPanel = vitals.gameObject.AddComponent<Image>();
            ApplyPanel(vitalsPanel, panelSprite);

            PixelText vitalityLabel = CreateText(vitals, "VitalityLabel", "VITALITY", font, 1,
                new Color(0.58f, 0.64f, 0.78f), new Vector2(8f, -5f), new Vector2(130f, 10f), PixelTextAlign.Left);
            vitalityLabel.raycastTarget = false;

            RectTransform hpBg = NewRect("HpBG", vitals);
            Place(hpBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -17f), new Vector2(138f, 9f));
            Image hpBgImage = hpBg.gameObject.AddComponent<Image>();
            hpBgImage.sprite = whiteSprite;
            hpBgImage.color = new Color(0.05f, 0.05f, 0.07f, 0.95f);
            hpBgImage.raycastTarget = false;

            RectTransform hpFillRt = NewRect("HpFill", vitals);
            Place(hpFillRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(9f, -18f), new Vector2(136f, 7f));
            Image hpFill = hpFillRt.gameObject.AddComponent<Image>();
            hpFill.sprite = whiteSprite;
            hpFill.color = new Color(0.82f, 0.18f, 0.22f, 1f);
            hpFill.raycastTarget = false;
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            hpFill.fillAmount = 1f;

            PixelText hpText = CreateText(vitals, "HpText", "HP 100/100", font, 1,
                new Color(0.88f, 0.88f, 0.94f), new Vector2(8f, -29f), new Vector2(140f, 10f), PixelTextAlign.Left);

            PixelText hint = CreateText(hudCanvasGo.transform, "Hint", "ASHFALL 01", font, 1,
                new Color(0.4f, 0.44f, 0.55f), new Vector2(-8f, -8f), new Vector2(80f, 10f), PixelTextAlign.Right);
            hint.rectTransform.anchorMin = new Vector2(1f, 1f);
            hint.rectTransform.anchorMax = new Vector2(1f, 1f);
            hint.rectTransform.pivot = new Vector2(1f, 1f);
            hint.rectTransform.anchoredPosition = new Vector2(-8f, -8f);

            // ---- mouse action icons (bottom-right)
            BuildActionIcon(hudCanvasGo.transform, "AttackButton", new Vector2(-104f, 8f), keyCircle, katanaGlyph,
                "LMB", font, glowSprite, out Image attackGlow, out Image attackBase, out Image attackGlyph, out PixelText attackLabel);
            BuildActionIcon(hudCanvasGo.transform, "DefenseButton", defensePos, keyCircle, shieldGlyph,
                "RMB", font, glowSprite, out Image defenseGlow, out Image defenseBase, out Image defenseGlyph, out PixelText defenseLabel);

            // Attack key sits in the bottom-left corner; defense stays bottom-right.
            RectTransform attackRoot = (RectTransform)hudCanvasGo.transform.Find("AttackButton");
            attackRoot.anchorMin = new Vector2(0f, 0f);
            attackRoot.anchorMax = new Vector2(0f, 0f);
            attackRoot.pivot = new Vector2(0f, 0f);
            attackRoot.anchoredPosition = attackPos;

            // ---- small weapon switch button left of attack (F, only when not aggroed)
            RectTransform switchRoot = NewRect("WeaponSwitchButton", hudCanvasGo.transform);
            Place(switchRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                switchPos, new Vector2(30f, 30f));
            Image switchBase = switchRoot.gameObject.AddComponent<Image>();
            switchBase.sprite = keyCircle;
            switchBase.color = new Color(0.24f, 0.27f, 0.35f, 0.9f);
            switchBase.raycastTarget = false;
            RectTransform switchGlyphRt = NewRect("SwapGlyph", switchRoot);
            Place(switchGlyphRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 3f), new Vector2(14f, 14f));
            Image switchGlyph = switchGlyphRt.gameObject.AddComponent<Image>();
            switchGlyph.sprite = swapGlyph;
            switchGlyph.color = new Color(0.42f, 0.45f, 0.54f);
            switchGlyph.raycastTarget = false;
            PixelText switchLabel = CreateText(switchRoot, "F", "F", font, 1,
                new Color(0.42f, 0.45f, 0.54f), new Vector2(0f, -10f), new Vector2(20f, 8f), PixelTextAlign.Center);

            // ---- radial weapon wheel centred on the attack key
            GameObject wheelGo = new GameObject("WeaponWheel", typeof(RectTransform));
            wheelGo.transform.SetParent(hudCanvasGo.transform, false);
            RectTransform wheelRt = wheelGo.GetComponent<RectTransform>();
            Place(wheelRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                wheelPos, new Vector2(96f, 96f));
            Image wheelBg = wheelGo.AddComponent<Image>();
            wheelBg.sprite = wheelRing;
            wheelBg.color = Color.white;
            wheelBg.raycastTarget = false;

            Image[] wheelIcons = new Image[4];
            Vector2[] wheelIconPos = { new Vector2(0f, 34f), new Vector2(-34f, 0f), new Vector2(0f, -34f), new Vector2(34f, 0f) };
            Sprite[] wheelSprites = { chainGlyph, bowGlyph, hammerGlyph, katanaGlyph };
            string[] wheelNames = { "ChainIcon", "BowIcon", "HammerIcon", "KatanaIcon" };
            for (int i = 0; i < 4; i++)
            {
                RectTransform iconRt = NewRect(wheelNames[i], wheelRt);
                Place(iconRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    wheelIconPos[i], new Vector2(20f, 20f));
                Image icon = iconRt.gameObject.AddComponent<Image>();
                icon.sprite = wheelSprites[i];
                icon.color = new Color(0.45f, 0.48f, 0.58f, 0.9f);
                icon.raycastTarget = false;
                wheelIcons[i] = icon;
            }

            RectTransform needleRt = NewRect("Needle", wheelRt);
            Place(needleRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(2f, 30f));
            Image needle = needleRt.gameObject.AddComponent<Image>();
            needle.sprite = whiteSprite;
            needle.color = new Color(1f, 0.82f, 0.42f, 0.95f);
            needle.raycastTarget = false;

            PixelText wheelName = CreateText(wheelRt, "WheelName", "KATANA", font, 1,
                new Color(1f, 0.9f, 0.7f), new Vector2(0f, 52f), new Vector2(130f, 10f), PixelTextAlign.Center);
            wheelName.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            wheelName.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            wheelName.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            wheelName.rectTransform.anchoredPosition = new Vector2(0f, 52f);
            wheelGo.SetActive(false);

            // ---- perfect-block timing ring (around the defense key)
            RectTransform defenseRoot = (RectTransform)hudCanvasGo.transform.Find("DefenseButton");
            RectTransform ringRt = NewRect("PerfectRing", defenseRoot);
            Place(ringRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(44f, 44f));
            Image perfectRing = ringRt.gameObject.AddComponent<Image>();
            perfectRing.sprite = AshfallArt.LoadSprite("UI/ui_perfect_ring.png");
            perfectRing.color = new Color(0.55f, 0.85f, 1f, 0f);
            perfectRing.raycastTarget = false;

            // ---- 100-rage direction choice (2s)
            GameObject transitionRoot = new GameObject("TransitionPrompt", typeof(RectTransform));
            transitionRoot.transform.SetParent(hudCanvasGo.transform, false);
            RectTransform transitionRt = transitionRoot.GetComponent<RectTransform>();
            Stretch(transitionRt);
            PixelText transitionTimer = CreateText(transitionRoot.transform, "TransitionTimer", "CHOOSE  2.0S", font, 2,
                new Color(0.65f, 0.88f, 1f), new Vector2(0f, -10f), new Vector2(340f, 18f), PixelTextAlign.Center);
            transitionTimer.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            transitionTimer.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            transitionTimer.rectTransform.pivot = new Vector2(0.5f, 1f);
            transitionTimer.rectTransform.anchoredPosition = new Vector2(0f, -10f);

            AddTransitionKey(transitionRoot.transform, "KeyW", "W", font, new Vector2(-74f, 58f), 2);
            AddTransitionKey(transitionRoot.transform, "KeyA", "A", font, new Vector2(-102f, 30f), 2);
            AddTransitionKey(transitionRoot.transform, "KeyS", "S", font, new Vector2(-74f, 7f), 1);
            AddTransitionKey(transitionRoot.transform, "KeyD", "D", font, new Vector2(-46f, 30f), 2);
            transitionRoot.SetActive(false);

            // ---- death overlay
            GameObject deathRoot = new GameObject("DeathOverlay", typeof(RectTransform), typeof(CanvasGroup));
            deathRoot.transform.SetParent(hudCanvasGo.transform, false);
            RectTransform deathRt = deathRoot.GetComponent<RectTransform>();
            Stretch(deathRt);
            CanvasGroup deathGroup = deathRoot.GetComponent<CanvasGroup>();
            deathGroup.alpha = 0f;
            deathGroup.blocksRaycasts = false;
            Image deathBlack = deathRoot.AddComponent<Image>();
            deathBlack.sprite = whiteSprite;
            deathBlack.color = new Color(0.01f, 0.01f, 0.02f, 0.68f);
            deathBlack.raycastTarget = false;

            PixelText deathTitle = CreateText(deathRoot.transform, "DeathTitle", "YOU DIED", font, 3,
                new Color(0.8f, 0.18f, 0.2f), new Vector2(0f, 20f), new Vector2(320f, 28f), PixelTextAlign.Center);
            deathTitle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            deathTitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            deathTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            deathTitle.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            deathTitle.rectTransform.sizeDelta = new Vector2(320f, 28f);

            PixelText deathSub = CreateText(deathRoot.transform, "DeathSub", "RESPAWNING...", font, 1,
                new Color(0.72f, 0.74f, 0.82f), new Vector2(0f, -14f), new Vector2(320f, 12f), PixelTextAlign.Center);
            deathSub.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            deathSub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            deathSub.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            deathSub.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            deathSub.rectTransform.sizeDelta = new Vector2(320f, 12f);

            // ---- hook references
            hud.hpFill = hpFill;
            hud.hpText = hpText;
            hud.hpFrame = vitalsPanel;
            hud.attackIconGlow = attackGlow;
            hud.attackIconBase = attackBase;
            hud.attackIconGlyph = attackGlyph;
            hud.weaponSwitchBase = switchBase;
            hud.weaponSwitchGlyph = switchGlyph;
            hud.weaponSwitchLabel = switchLabel;
            hud.weaponWheel = wheelGo;
            hud.weaponWheelRoot = wheelRt;
            hud.wheelNeedle = needle;
            hud.wheelIcons = wheelIcons;
            hud.wheelName = wheelName;
            hud.attackIconLabel = attackLabel;
            hud.katanaIcon = katanaGlyph;
            hud.chainIcon = chainGlyph;
            hud.hammerIcon = hammerGlyph;
            hud.bowIcon = bowGlyph;
            hud.defenseIconGlow = defenseGlow;
            hud.defenseIconBase = defenseBase;
            hud.defenseIconGlyph = defenseGlyph;
            hud.defenseIconLabel = defenseLabel;
            hud.attackEdgeBase = attackEdgeBase;
            hud.attackEdgeFill = attackEdgeFill;
            hud.defenseEdgeBase = defenseEdgeBase;
            hud.defenseEdgeFill = defenseEdgeFill;
            hud.stanceTransitionImage = stanceTransition;
            hud.transitionAttackToDefense = attackToDefenseFrames;
            hud.transitionDefenseToAttack = defenseToAttackFrames;
            hud.transitionFps = 24f;
            hud.perfectRing = perfectRing;
            hud.transitionPrompt = transitionRoot;
            hud.transitionTimerText = transitionTimer;
            hud.deathGroup = deathGroup;
            hud.deathTitle = deathTitle;
            hud.deathSub = deathSub;
            hud.hintText = hint;

            return hud;
        }

        // ------------------------------------------------------------------ UI helpers
        private static void AddTransitionKey(Transform parent, string name, string label, Texture font, Vector2 pos, int scale)
        {
            PixelText text = CreateText(parent, name, label, font, scale, new Color(0.65f, 0.88f, 1f, 0.95f),
                pos, new Vector2(28f, 10f * scale), PixelTextAlign.Center);
            text.rectTransform.anchorMin = new Vector2(1f, 0f);
            text.rectTransform.anchorMax = new Vector2(1f, 0f);
            text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = pos;
        }

        private static void BuildActionIcon(Transform parent, string name, Vector2 anchoredPos, Sprite circle, Sprite glyph,
            string label, Texture font, Sprite glowSprite, out Image glow, out Image baseImage, out Image glyphImage, out PixelText labelText)
        {
            RectTransform root = NewRect(name, parent);
            Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), anchoredPos, new Vector2(44f, 44f));

            RectTransform glowRt = NewRect("Glow", root);
            Place(glowRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(60f, 60f));
            glow = glowRt.gameObject.AddComponent<Image>();
            glow.sprite = glowSprite;
            glow.color = new Color(1f, 0.2f, 0.2f, 0f);
            glow.raycastTarget = false;

            RectTransform baseRt = NewRect("Circle", root);
            Stretch(baseRt);
            baseImage = baseRt.gameObject.AddComponent<Image>();
            baseImage.sprite = circle;
            baseImage.color = new Color(0.45f, 0.47f, 0.54f, 1f);
            baseImage.raycastTarget = false;

            RectTransform glyphRt = NewRect("Glyph", root);
            Place(glyphRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 4f), new Vector2(22f, 22f));
            glyphImage = glyphRt.gameObject.AddComponent<Image>();
            glyphImage.sprite = glyph;
            glyphImage.color = new Color(0.68f, 0.7f, 0.76f, 0.9f);
            glyphImage.raycastTarget = false;

            labelText = CreateText(root, name + "Label", label, font, 1,
                new Color(0.5f, 0.52f, 0.6f), new Vector2(0f, 2f), new Vector2(40f, 8f), PixelTextAlign.Center);
            labelText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            labelText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            labelText.rectTransform.pivot = new Vector2(0.5f, 0f);
            labelText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        }

        private static GameObject CreateCanvas(string name, int order)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 270f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 16f;
            return go;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        private static Image CreateFullscreenImage(Transform parent, string name, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            Stretch(rt);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void ApplyPanel(Image img, Sprite panelSprite)
        {
            img.sprite = panelSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, 0.96f);
            img.raycastTarget = false;
            if (panelSprite != null) img.pixelsPerUnitMultiplier = 1f;
        }

        private static PixelText CreateText(Transform parent, string name, string value, Texture font, int scale, Color color,
            Vector2 pos, Vector2 size, PixelTextAlign align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            PixelText text = go.AddComponent<PixelText>();
            text.SetFont(font);
            text.scale = scale;
            text.tracking = 1;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.SetText(value);
            return text;
        }
    }
}
