using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>
    /// Minimal pixel HUD. Attack time is shown by the left red U-band; defense
    /// rage is shown by the mirrored right blue U-band. No numeric timers/rage.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public PlayerController player;
        public CombatStanceManager combat;
        public EnemyWarden enemy;

        [Header("Vitals")]
        public Image hpFill;
        public PixelText hpText;
        public Image hpFrame;

        [Header("Action icons")]
        public Image attackIconGlow;
        public Image attackIconBase;
        public Image attackIconGlyph;
        public PixelText attackIconLabel;
        public Sprite katanaIcon;
        public Sprite chainIcon;
        public Sprite hammerIcon;
        public Sprite bowIcon;
        public Image defenseIconGlow;
        public Image defenseIconBase;
        public Image defenseIconGlyph;
        public PixelText defenseIconLabel;

        [Header("Stance U-bands")]
        public Image attackEdgeBase;
        public Image attackEdgeFill;
        public Image defenseEdgeBase;
        public Image defenseEdgeFill;

        [Header("Stance transition")]
        public Image stanceTransitionImage;
        public Sprite[] transitionAttackToDefense;
        public Sprite[] transitionDefenseToAttack;
        public float transitionFps = 24f;

        [Header("Weapon switch")]
        public Image weaponSwitchBase;
        public Image weaponSwitchGlyph;
        public PixelText weaponSwitchLabel;
        public GameObject weaponWheel;
        public RectTransform weaponWheelRoot;
        public Image wheelNeedle;
        public Image[] wheelIcons;
        public PixelText wheelName;

        [Header("Perfect block / direction choice")]
        public Image perfectRing;
        public GameObject transitionPrompt;
        public PixelText transitionTimerText;

        [Header("Death")]
        public CanvasGroup deathGroup;
        public PixelText deathTitle;
        public PixelText deathSub;

        [Header("Footer")]
        public PixelText controlsText;
        public PixelText hintText;

        private bool hasLastStance;
        private CombatStance lastStance;
        private Sprite[] transitionFrames;
        private float transitionStart;
        private bool transitionPlaying;
        private bool wheelOpen;
        private int wheelSelected;
        private static readonly WeaponType[] WheelOrder =
        {
            WeaponType.Chain, WeaponType.Bow, WeaponType.Hammer, WeaponType.Katana
        };
        private static readonly float[] WheelAngles = { 0f, 90f, 180f, -90f };

        private void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (combat == null) combat = FindObjectOfType<CombatStanceManager>();
            if (enemy == null) enemy = FindObjectOfType<EnemyWarden>();
            if (deathGroup != null) deathGroup.alpha = 0f;
            if (transitionPrompt != null) transitionPrompt.SetActive(false);
            if (perfectRing != null) perfectRing.color = new Color(0.55f, 0.85f, 1f, 0f);
            if (stanceTransitionImage != null) stanceTransitionImage.enabled = false;
            if (weaponWheel != null) weaponWheel.SetActive(false);
            HideStanceEdges();
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindObjectOfType<PlayerController>();
                if (player == null) return;
            }

            float hp = player.MaxHealth > 0 ? (float)player.Health / player.MaxHealth : 0f;
            if (hpFill != null) hpFill.fillAmount = hp;
            if (hpText != null) hpText.SetText($"HP {player.Health:000}/{player.MaxHealth:000}");
            if (hpFill != null)
                hpFill.color = Color.Lerp(new Color(0.85f, 0.18f, 0.2f), new Color(0.85f, 0.2f, 0.26f), hp);
            if (deathGroup != null)
                deathGroup.alpha = Mathf.MoveTowards(deathGroup.alpha, player.IsDead ? 1f : 0f, Time.unscaledDeltaTime * 4f);

            UpdateCombatUi();
            UpdateStanceTransition();
            UpdateWeaponWheel();
        }

        private void UpdateCombatUi()
        {
            if (combat == null)
            {
                if (transitionPrompt != null) transitionPrompt.SetActive(false);
                HideStanceEdges();
                HidePerfectRing();
                return;
            }

            bool attack = combat.Stance == CombatStance.Attack;
            bool defense = combat.Stance == CombatStance.Defense;
            bool transition = combat.Stance == CombatStance.Transition;

            // Attack -> Defense plays immediately; Defense -> Attack plays only after
            // the four-direction choice has resolved (Transition -> Attack).
            if (hasLastStance && combat.Stance != lastStance)
            {
                if (combat.Stance == CombatStance.Defense && lastStance == CombatStance.Attack)
                    BeginStanceTransition(transitionAttackToDefense);
                else if (combat.Stance == CombatStance.Attack
                         && (lastStance == CombatStance.Transition || lastStance == CombatStance.Defense))
                    BeginStanceTransition(transitionDefenseToAttack);
            }
            lastStance = combat.Stance;
            hasLastStance = true;

            if (transitionPrompt != null) transitionPrompt.SetActive(transition);
            if (transition && transitionTimerText != null)
                transitionTimerText.SetText($"CHOOSE  {combat.TransitionTimeRemaining:0.0}S");

            // The defense U-band stays lit at full rage while the four-direction choice is open.
            UpdateStanceEdges(attack, defense || transition);

            HidePerfectRing();
            if (defense)
            {
                float t = combat.NearestMeleeTimeToHit();
                if (t > 0f && t <= 0.6f)
                {
                    float size = t >= 0.5f ? 120f : Mathf.Lerp(44f, 120f, Mathf.InverseLerp(combat.PerfectWindow, 0.5f, t));
                    RectTransform rt = perfectRing.rectTransform;
                    rt.sizeDelta = new Vector2(size, size);
                    bool window = t <= combat.PerfectWindow;
                    perfectRing.color = window
                        ? new Color(1f, 0.9f, 0.55f, 0.95f)
                        : new Color(0.55f, 0.85f, 1f, 0.8f);
                }
            }

            Color activeAttack = new Color(1f, 0.24f, 0.26f, 1f);
            Color activeDefense = new Color(0.3f, 0.66f, 1f, 1f);
            Color idleColor = new Color(0.45f, 0.47f, 0.54f, 0.8f);
            Color inactiveGlyph = new Color(0.68f, 0.7f, 0.76f, 0.78f);
            Color activeGlyph = new Color(1f, 0.97f, 0.94f, 1f);
            float pulse = 0.34f + 0.16f * Mathf.Sin(Time.unscaledTime * 6f);

            if (attackIconBase != null) attackIconBase.color = attack ? activeAttack : idleColor;
            if (attackIconGlyph != null)
            {
                Sprite wanted = katanaIcon;
                if (player != null)
                {
                    switch (player.CurrentWeapon)
                    {
                        case WeaponType.Chain: wanted = chainIcon != null ? chainIcon : katanaIcon; break;
                        case WeaponType.Hammer: wanted = hammerIcon != null ? hammerIcon : katanaIcon; break;
                        case WeaponType.Bow: wanted = bowIcon != null ? bowIcon : katanaIcon; break;
                        default: wanted = katanaIcon; break;
                    }
                }
                if (wanted != null) attackIconGlyph.sprite = wanted;
                attackIconGlyph.color = attack ? activeGlyph : inactiveGlyph;
            }
            if (attackIconLabel != null) attackIconLabel.color = attack ? activeAttack : idleColor;
            if (attackIconGlow != null)
            {
                Color glow = activeAttack;
                glow.a = attack ? pulse : 0f;
                attackIconGlow.color = glow;
            }

            bool defenseLit = defense || transition;
            if (defenseIconBase != null) defenseIconBase.color = defenseLit ? activeDefense : idleColor;
            if (defenseIconGlyph != null) defenseIconGlyph.color = defenseLit ? activeGlyph : inactiveGlyph;
            if (defenseIconLabel != null) defenseIconLabel.color = defenseLit ? activeDefense : idleColor;
            if (defenseIconGlow != null)
            {
                Color glow = activeDefense;
                glow.a = defenseLit ? pulse : 0f;
                defenseIconGlow.color = glow;
            }
        }

        private void UpdateWeaponWheel()
        {
            bool safe = player != null && player.CanSwitchWeapon();
            Color lit = new Color(1f, 0.82f, 0.42f, 0.95f);
            Color dim = new Color(0.24f, 0.27f, 0.35f, 0.9f);
            if (weaponSwitchBase != null) weaponSwitchBase.color = safe ? lit : dim;
            if (weaponSwitchGlyph != null) weaponSwitchGlyph.color = safe ? new Color(1f, 0.95f, 0.82f) : new Color(0.42f, 0.45f, 0.54f);
            if (weaponSwitchLabel != null) weaponSwitchLabel.color = safe ? lit : dim;

            if (player != null && player.IsDead && wheelOpen) CloseWeaponWheel(false);
            if (!safe && wheelOpen) CloseWeaponWheel(false);
            if (!safe) return;

            if (Input.GetKeyDown(KeyCode.F))
            {
                if (wheelOpen) CloseWeaponWheel(false);
                else OpenWeaponWheel();
            }
            if (!wheelOpen) return;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                CloseWeaponWheel(false);
                return;
            }

            UpdateWheelSelection();
            if (Input.GetMouseButtonDown(0)) CloseWeaponWheel(true);
        }

        private void OpenWeaponWheel()
        {
            if (weaponWheel == null || player == null) return;
            wheelOpen = true;
            wheelSelected = 0;
            for (int i = 0; i < WheelOrder.Length; i++)
                if (WheelOrder[i] == player.CurrentWeapon) wheelSelected = i;
            player.WeaponWheelOpen = true;
            weaponWheel.SetActive(true);
            ApplyWheelSelection();
        }

        private void CloseWeaponWheel(bool apply)
        {
            wheelOpen = false;
            if (weaponWheel != null) weaponWheel.SetActive(false);
            if (player != null)
            {
                player.WeaponWheelOpen = false;
                if (apply) player.SetWeapon(WheelOrder[wheelSelected]);
            }
        }

        private void UpdateWheelSelection()
        {
            if (weaponWheelRoot == null) return;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null,
                weaponWheelRoot.TransformPoint(weaponWheelRoot.rect.center));
            Vector2 d = (Vector2)Input.mousePosition - center;
            if (d.magnitude > 10f)
            {
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                if (ang >= -45f && ang < 45f) wheelSelected = 3;        // right: katana
                else if (ang >= 45f && ang < 135f) wheelSelected = 0;   // up: chain
                else if (ang >= 135f || ang < -135f) wheelSelected = 1; // left: bow
                else wheelSelected = 2;                                 // down: hammer
            }
            ApplyWheelSelection();
        }

        private void ApplyWheelSelection()
        {
            if (wheelIcons != null)
            {
                for (int i = 0; i < wheelIcons.Length; i++)
                {
                    if (wheelIcons[i] == null) continue;
                    bool on = i == wheelSelected;
                    wheelIcons[i].color = on ? new Color(1f, 0.9f, 0.55f, 1f) : new Color(0.78f, 0.84f, 0.95f, 1f);
                    wheelIcons[i].rectTransform.localScale = on ? new Vector3(1.35f, 1.35f, 1f) : Vector3.one;
                }
            }
            if (wheelNeedle != null)
                wheelNeedle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, WheelAngles[wheelSelected]);
            if (wheelName != null) wheelName.SetText(WeaponDisplayName(WheelOrder[wheelSelected]));
        }

        private static string WeaponDisplayName(WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.Chain: return "CHAIN";
                case WeaponType.Hammer: return "HAMMER";
                case WeaponType.Bow: return "BOW";
                default: return "KATANA";
            }
        }

        private void UpdateStanceEdges(bool attack, bool defense)
        {
            if (transitionPlaying)
            {
                HideStanceEdges();
                return;
            }

            if (attackEdgeBase != null) attackEdgeBase.enabled = attack;
            if (attackEdgeFill != null) attackEdgeFill.enabled = attack;
            if (defenseEdgeBase != null) defenseEdgeBase.enabled = defense;
            if (defenseEdgeFill != null) defenseEdgeFill.enabled = defense;

            if (attack)
            {
                float ratio = combat.AttackDuration > 0f
                    ? Mathf.Clamp01(combat.AttackTimeRemaining / combat.AttackDuration) : 0f;
                if (attackEdgeBase != null)
                    attackEdgeBase.color = new Color(1f, 0.48f, 0.43f, 0.55f);
                if (attackEdgeFill != null)
                {
                    attackEdgeFill.color = new Color(1f, 0.09f, 0.08f, 0.95f);
                    // The left U occupies only the left half-circle, so 0.5 = full U.
                    attackEdgeFill.fillAmount = ratio * 0.5f;
                }
            }

            if (defense)
            {
                float ratio = combat.MaxRage > 0 ? Mathf.Clamp01((float)combat.Rage / combat.MaxRage) : 0f;
                if (defenseEdgeBase != null)
                    defenseEdgeBase.color = new Color(0.55f, 0.86f, 1f, 0.55f);
                if (defenseEdgeFill != null)
                {
                    defenseEdgeFill.color = new Color(0.08f, 0.3f, 0.8f, 0.95f);
                    defenseEdgeFill.fillAmount = ratio * 0.5f;
                }
            }
        }

        private void HideStanceEdges()
        {
            if (attackEdgeBase != null) attackEdgeBase.enabled = false;
            if (attackEdgeFill != null) attackEdgeFill.enabled = false;
            if (defenseEdgeBase != null) defenseEdgeBase.enabled = false;
            if (defenseEdgeFill != null) defenseEdgeFill.enabled = false;
        }

        private void BeginStanceTransition(Sprite[] frames)
        {
            if (frames == null || frames.Length == 0) return;
            transitionFrames = frames;
            transitionPlaying = true;
            transitionStart = Time.unscaledTime;
            if (stanceTransitionImage != null)
            {
                stanceTransitionImage.enabled = true;
                stanceTransitionImage.sprite = frames[0];
            }
        }

        private void UpdateStanceTransition()
        {
            if (!transitionPlaying) return;
            float elapsed = Time.unscaledTime - transitionStart;
            int index = Mathf.FloorToInt(elapsed * Mathf.Max(1f, transitionFps));
            if (transitionFrames == null || index >= transitionFrames.Length)
            {
                transitionPlaying = false;
                transitionFrames = null;
                if (stanceTransitionImage != null) stanceTransitionImage.enabled = false;
                return;
            }
            if (stanceTransitionImage != null)
            {
                stanceTransitionImage.enabled = true;
                stanceTransitionImage.sprite = transitionFrames[index];
            }
        }

        private void HidePerfectRing()
        {
            if (perfectRing != null) perfectRing.color = new Color(0.55f, 0.85f, 1f, 0f);
        }
    }
}
