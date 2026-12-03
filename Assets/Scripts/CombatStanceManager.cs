using System;
using UnityEngine;

namespace Ashfall
{
    public enum CombatStance { Neutral, Attack, Defense, Transition }

    /// <summary>
    /// Mind-map combat loop.
    /// Neutral: first attack decides the stance (player wins same-frame ties).
    /// Attack (4s): world enemies/projectiles run at 10%, player attacks with the current weapon.
    /// Defense: tap/hold RMB to guard; blocks give 5 rage, perfect blocks 30; holding drains rage.
    /// At 100 rage: brief slow-motion direction choice (W/A/S/D, 2s timeout) then Attack.
    /// </summary>
    public class CombatStanceManager : MonoBehaviour
    {
        private static CombatStanceManager instance;

        public static CombatStanceManager Instance
        {
            get
            {
                if (instance == null)
                    instance = UnityEngine.Object.FindObjectOfType<CombatStanceManager>();
                return instance;
            }
            private set { instance = value; }
        }

        public static float EnemyMoveSpeedScale { get; private set; } = 1f;
        public static float EnemyAttackSpeedScale { get; private set; } = 1f;
        public static float EnemyAnimationSpeedScale { get; private set; } = 1f;
        public static float ProjectileSpeedScale { get; private set; } = 1f;

        [Header("References")]
        public PlayerController player;

        [Header("Core rules")]
        public float attackStanceDuration = 4f;
        public int maxRage = 100;
        public int normalBlockRage = 20;
        public int perfectBlockRage = 70;
        [Range(0f, 1f)] public float attackStanceEnemySlow = 0.1f;
        public float engageRange = 9f;
        public float neutralAfterNoEnemyOnScreen = 3f;

        [Header("Hold-shield drain")]
        public float holdDrainDelay = 1f;
        public float holdDrainStartRate = 3f;
        public float holdDrainRamp = 6f;

        [Header("Rage transition")]
        public float transitionDuration = 2f;
        public float transitionTimeScale = 0.2f;
        public float perfectWindow = 0.14f;

        public CombatStance Stance { get; private set; } = CombatStance.Neutral;
        public float AttackTimeRemaining => Stance == CombatStance.Attack ? Mathf.Max(0f, attackTimer) : 0f;
        public float AttackDuration => attackStanceDuration;
        public float TransitionTimeRemaining => Stance == CombatStance.Transition ? Mathf.Max(0f, transitionTimer) : 0f;
        public bool IsTransitioning => Stance == CombatStance.Transition;
        public int Rage => rage;
        public int MaxRage => maxRage;
        public int NormalBlockRage => normalBlockRage;
        public int PerfectBlockRage => perfectBlockRage;
        public float PerfectWindow => perfectWindow;

        public event Action<CombatStance> StanceChanged;

        private float attackTimer;
        private float transitionTimer;
        private int rage;
        private float holdTime;
        private float rageDrainCarry;
        private float noEnemyOnScreenTimer;
        private bool playerAttackPending;
        private bool enemyAttackPending;
        private int playerAttackFrame;
        private int enemyAttackFrame;
        private EnemyWarden[] enemies;
        private bool bowLeapPending;
        private bool hammerSpinPending;
        private bool chainHookPending;

        private void Awake()
        {
            instance = this;
            ResetStatics();
        }

        private void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerController>();
            RefreshEnemies();
            EnterNeutral();
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindObjectOfType<PlayerController>();
                if (player == null) return;
            }

            bool enemyOnScreen = AnyEnemyOnScreen();
            if (enemyOnScreen) noEnemyOnScreenTimer = 0f;
            else noEnemyOnScreenTimer += Time.deltaTime;

            if (player.IsDead && Stance != CombatStance.Neutral)
            {
                EnterNeutral();
            }
            else if (Stance != CombatStance.Neutral && !enemyOnScreen &&
                     noEnemyOnScreenTimer >= neutralAfterNoEnemyOnScreen)
            {
                EnterNeutral();
            }

            if (Stance == CombatStance.Transition)
            {
                Time.timeScale = transitionTimeScale;
                transitionTimer -= Time.unscaledDeltaTime;
                if (transitionTimer <= 0f)
                {
                    EnterAttack();
                    return;
                }
                int dir = ReadTransitionDirection();
                if (dir >= 0)
                {
                    player.ExecuteDirectionalSkill(dir);
                    EnterAttack();
                    if (dir == 1) bowLeapPending = true;
                    else if (dir == 2) hammerSpinPending = true;
                    else if (dir == 0) chainHookPending = true;
                    return;
                }
                ApplyScales();
                return;
            }

            if (Stance == CombatStance.Attack)
            {
                // A bow leap / S hammer spin pause the 4s window until the skill ends.
                if (bowLeapPending || hammerSpinPending || chainHookPending)
                {
                    if (player != null && player.IsDirectionalSkillActive)
                    {
                        ApplyScales();
                        return;
                    }
                    bowLeapPending = false;
                    hammerSpinPending = false;
                    chainHookPending = false;
                }
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    attackTimer = 0f;
                    EnterDefense();
                }
            }
            else if (Stance == CombatStance.Defense)
            {
                TickHoldDrain();
            }

            ApplyScales();
        }

        private void LateUpdate()
        {
            if (Stance != CombatStance.Neutral)
            {
                ClearPending();
                return;
            }
            if (!playerAttackPending && !enemyAttackPending) return;

            if (playerAttackPending && (!enemyAttackPending || playerAttackFrame <= enemyAttackFrame))
                EnterAttack();
            else if (enemyAttackPending)
                EnterDefense();

            ClearPending();
        }

        public void NotifyPlayerAttack(PlayerController who)
        {
            if (Stance != CombatStance.Neutral || who == null || who.IsDead) return;
            if (!HasEngageableEnemy()) return;
            playerAttackPending = true;
            playerAttackFrame = Time.frameCount;
        }

        public void NotifyEnemyAttack(EnemyWarden enemy)
        {
            if (Stance != CombatStance.Neutral || enemy == null) return;
            if (player == null || player.IsDead || enemy.IsDead) return;
            if (Vector2.Distance(enemy.transform.position, player.transform.position) > engageRange + 3f) return;
            enemyAttackPending = true;
            enemyAttackFrame = Time.frameCount;
        }

        public bool IsPerfectWindowOpen()
        {
            if (enemies == null) return false;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyWarden e = enemies[i];
                if (e == null || e.IsDead) continue;
                float t = e.MeleeTimeToHit;
                if (t > 0f && t <= perfectWindow) return true;
            }
            return false;
        }

        public float NearestMeleeTimeToHit()
        {
            float best = float.MaxValue;
            if (enemies == null) return -1f;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyWarden e = enemies[i];
                if (e == null || e.IsDead) continue;
                float t = e.MeleeTimeToHit;
                if (t > 0f && t < best) best = t;
            }
            return best == float.MaxValue ? -1f : best;
        }

        public void OnBlockSuccess(bool perfect, bool ranged)
        {
            if (Stance != CombatStance.Defense) return;
            int gain = perfect ? (ranged ? normalBlockRage + perfectBlockRage : perfectBlockRage) : normalBlockRage;
            rage = Mathf.Min(maxRage, rage + gain);
            if (rage >= maxRage)
            {
                EnterTransition();
            }
        }

        private void TickHoldDrain()
        {
            if (player == null || !player.IsHoldingGuard)
            {
                holdTime = 0f;
                rageDrainCarry = 0f;
                return;
            }

            holdTime += Time.deltaTime;
            if (holdTime <= holdDrainDelay) return;

            float rate = holdDrainStartRate + (holdTime - holdDrainDelay) * holdDrainRamp;
            rageDrainCarry += rate * Time.deltaTime;
            int loss = Mathf.FloorToInt(rageDrainCarry);
            if (loss > 0)
            {
                rageDrainCarry -= loss;
                rage = Mathf.Max(0, rage - loss);
                if (rage <= 0)
                {
                    rage = 0;
                    player.BreakGuard();
                    holdTime = 0f;
                    rageDrainCarry = 0f;
                }
            }
        }

        private int ReadTransitionDirection()
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return 0;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return 1;
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return 2;
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return 3;
            return -1;
        }

        private void EnterAttack()
        {
            Time.timeScale = 1f;
            bowLeapPending = false;
            hammerSpinPending = false;
            chainHookPending = false;
            attackTimer = attackStanceDuration;
            rage = 0;
            holdTime = 0f;
            SetStance(CombatStance.Attack);
            ApplyScales();
        }

        private void EnterDefense()
        {
            Time.timeScale = 1f;
            bowLeapPending = false;
            hammerSpinPending = false;
            chainHookPending = false;
            attackTimer = 0f;
            rage = 0;
            holdTime = 0f;
            SetStance(CombatStance.Defense);
            ApplyScales();
        }

        private void EnterTransition()
        {
            Time.timeScale = transitionTimeScale;
            transitionTimer = transitionDuration;
            rage = maxRage;
            holdTime = 0f;
            SetStance(CombatStance.Transition);
            ApplyScales();
        }

        private void EnterNeutral()
        {
            Time.timeScale = 1f;
            bowLeapPending = false;
            hammerSpinPending = false;
            chainHookPending = false;
            attackTimer = 0f;
            transitionTimer = 0f;
            rage = 0;
            holdTime = 0f;
            SetStance(CombatStance.Neutral);
            ClearPending();
            ApplyScales();
        }

        private void SetStance(CombatStance next)
        {
            if (Stance == next) return;
            Stance = next;
            StanceChanged?.Invoke(next);
        }

        private void ApplyScales()
        {
            float slow = Stance == CombatStance.Attack ? attackStanceEnemySlow : 1f;
            EnemyMoveSpeedScale = slow;
            EnemyAttackSpeedScale = slow;
            EnemyAnimationSpeedScale = slow;
            ProjectileSpeedScale = Stance == CombatStance.Attack ? attackStanceEnemySlow : 1f;
        }

        private void ResetStatics()
        {
            EnemyMoveSpeedScale = 1f;
            EnemyAttackSpeedScale = 1f;
            EnemyAnimationSpeedScale = 1f;
            ProjectileSpeedScale = 1f;
        }

        private void RefreshEnemies()
        {
            enemies = FindObjectsOfType<EnemyWarden>();
        }

        private bool AnyEnemyOnScreen()
        {
            if (enemies == null || enemies.Length == 0) RefreshEnemies();
            if (enemies == null) return false;
            Camera cam = Camera.main;
            if (cam == null) return AnyLivingEnemy();
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyWarden e = enemies[i];
                if (e == null || e.IsDead) continue;
                Vector3 vp = cam.WorldToViewportPoint(e.transform.position + Vector3.up * 1.1f);
                if (vp.z > 0f && vp.x >= -0.03f && vp.x <= 1.03f && vp.y >= -0.03f && vp.y <= 1.03f)
                    return true;
            }
            return false;
        }

        private bool AnyLivingEnemy()
        {
            if (enemies == null || enemies.Length == 0) RefreshEnemies();
            if (enemies == null) return false;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && !enemies[i].IsDead) return true;
            }
            return false;
        }

        private bool HasEngageableEnemy()
        {
            if (enemies == null || enemies.Length == 0) RefreshEnemies();
            if (enemies == null) return false;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyWarden e = enemies[i];
                if (e == null || e.IsDead) continue;
                bool aware = e.State != EnemyWarden.WardenState.Patrol && e.State != EnemyWarden.WardenState.Return;
                if (aware || e.DistanceToPlayer <= engageRange) return true;
            }
            return false;
        }

        private void ClearPending()
        {
            playerAttackPending = false;
            enemyAttackPending = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            ResetStatics();
            Time.timeScale = 1f;
        }
    }
}
