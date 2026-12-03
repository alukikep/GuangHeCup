using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>
    /// The Warden: patrols a stretch of dungeon, spots the player inside its circular
    /// detection radius, chases, attacks, and loses aggro exactly 10 seconds after the
    /// player escapes the radius. Its search countdown is drawn both in the world and HUD.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyWarden : MonoBehaviour
    {
        public enum WardenState { Patrol, Alert, Chase, Charge, Search, Return, Dead }

        [Header("Patrol")]
        public float patrolLeft = 20f;
        public float patrolRight = 31f;
        public float patrolSpeed = 2.0f;
        public float chaseSpeed = 4.8f;
        public float searchSpeed = 2.35f;
        public float returnSpeed = 2.6f;
        public float patrolPause = 1.15f;

        [Header("Senses")]
        [Tooltip("Radius of the circular detection zone in world units.")]
        public float detectionRadius = 7.5f;
        [Tooltip("Seconds out of range before aggro is dropped.")]
        public float aggroLoseTime = 10f;

        [Header("Combat")]
        public float attackRange = 1.8f;
        public float attackWindup = 0.45f;
        public float attackRecovery = 0.28f;
        [Header("Random attack interval")]
        public float attackCooldownMin = 0.18f;
        public float attackCooldownMax = 0.50f;
        public int maxHealth = 90;
        public int attackDamage = 15;
        public Vector2 attackBoxSize = new Vector2(1.9f, 1.7f);
        public float attackBoxOffsetX = 1.1f;
        public float attackBoxOffsetY = 1.15f;

        [Header("Charge attack")]
        public float chargeMinRange = 2.6f;
        public float chargeMaxRange = 7.5f;
        public float chargeBackstepDuration = 0.16f;
        public float chargeBackstepSpeed = 6f;
        public float chargeWindup = 0.24f;
        public float chargeSpeed = 26f;
        public float chargeMaxDashTime = 0.45f;
        public float chargeRecovery = 0.25f;
        public int chargeDamage = 18;
        public float chargeCooldownMin = 1.5f;
        public float chargeCooldownMax = 2.6f;

        [Header("References")]
        public SpriteAnimator animator;
        public SpriteRenderer spriteRenderer;
        public Sprite whiteSprite;
        public Sprite sparkSprite;
        public Sprite dustSprite;
        public Sprite parryMarkSprite;
        public Transform shadow;

        private Rigidbody2D rb;
        private BoxCollider2D body;
        private PlayerController player;
        private LayerMask groundMask;
        private LayerMask playerMask;

        private WardenState state = WardenState.Patrol;
        private float stateTimer;
        private bool patrolRightSide = true;
        private float desiredVX;
        private bool facingRight = true;
        private bool grounded;
        private float searchWanderDir = 1f;
        private bool searchFallback;

        private float aggroTimer;
        private GameObject parryMark;
        private Image parryFill;
        private Vector2 lastSeen;
        private float attackTimer;
        private float attackElapsed;
        private bool attackHitDone;
        private float cooldownTimer;
        private float chargeCooldown;
        private float chargeTimer;
        private float chargeDashTimer;
        private float chargeDir = 1f;
        private float chargeTargetX;
        private bool chargeHitDone;
        private float chargeTrailTimer;
        private enum ChargePhase { None, Backstep, Windup, Dash, Recovery }
        private ChargePhase chargePhase;
        private float hurtTimer;
        private float flashTimer;
        private float launchTimer;
        private int health;
        private bool dead;
        private Vector2 spawnPosition;

        private Transform healthBar;
        private Transform healthFill;
        private const float HealthBarWidth = 2.0f;
        private const float HealthBarScale = 4.0f;

        public event Action<WardenState> StateChanged;

        public WardenState State => state;
        public float AggroCountdown => state == WardenState.Search ? Mathf.Max(0f, aggroTimer) : 0f;
        public float DetectionRadius => detectionRadius;
        public float AggroLoseTime => aggroLoseTime;
        public bool IsDead => dead;
        public int Health => health;
        public int MaxHealth => maxHealth;
        public PlayerController Target => player;
        public float MeleeTimeToHit
        {
            get
            {
                if (dead) return -1f;

                if (state == WardenState.Chase)
                {
                    if (attackTimer <= 0f || attackHitDone) return -1f;
                    float t = attackWindup - attackElapsed;
                    return t > 0f ? t : -1f;
                }

                // Charge attacks are also parryable: estimate the time until the
                // dash reaches melee range (x distance only, matching the hit test).
                if (state == WardenState.Charge)
                {
                    if (chargeHitDone || player == null) return -1f;
                    if (chargePhase != ChargePhase.Windup && chargePhase != ChargePhase.Dash) return -1f;
                    float speed = Mathf.Max(0.01f,
                        chargeSpeed * Mathf.Max(0.01f, CombatStanceManager.EnemyMoveSpeedScale));
                    float dist = Mathf.Abs(player.transform.position.x - transform.position.x);
                    float travel = Mathf.Max(0f, dist - 1.0f) / speed;
                    return chargePhase == ChargePhase.Windup ? chargeTimer + travel : travel;
                }

                return -1f;
            }
        }
        public bool IsMeleeAttackIncoming => MeleeTimeToHit > 0f;
        public bool IsCharging => state == WardenState.Charge;

        /// <summary>True while this Warden is actively locked onto the player.</summary>
        public bool IsAggroed => !dead && (state == WardenState.Alert || state == WardenState.Chase || state == WardenState.Charge);

        public string StateDisplay
        {
            get
            {
                switch (state)
                {
                    case WardenState.Patrol: return "PATROL";
                    case WardenState.Alert: return "ALERT";
                    case WardenState.Chase: return "CHASE";
                    case WardenState.Charge: return "CHARGE";
                    case WardenState.Search: return "SEARCH";
                    case WardenState.Return: return "RETURN";
                    case WardenState.Dead: return "DOWN";
                    default: return "?";
                }
            }
        }

        public float DistanceToPlayer
        {
            get
            {
                if (player == null) return 999f;
                Vector2 a = (Vector2)transform.position + Vector2.up * 0.9f;
                Vector2 b = (Vector2)player.transform.position + Vector2.up * 0.95f;
                return Vector2.Distance(a, b);
            }
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<BoxCollider2D>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<SpriteAnimator>();
            rb.gravityScale = 3.1f;
            rb.freezeRotation = true;
            groundMask = LayerMask.GetMask("Ground");
            playerMask = LayerMask.GetMask("Player");
            health = maxHealth;
            spawnPosition = transform.position;
            chargeCooldown = UnityEngine.Random.Range(1.2f, 2.5f);
        }

        private void Start()
        {
            player = FindObjectOfType<PlayerController>();
            CreateAlertIcon();
            CreateParryMark();
            SetState(WardenState.Patrol, true);
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindObjectOfType<PlayerController>();
                if (player == null) return;
            }

            TickTimers();
            if (dead)
            {
                UpdateVisuals();
                UpdateAnim();
                return;
            }

            if (hurtTimer > 0f)
            {
                desiredVX = 0f;
                UpdateVisuals();
                UpdateAnim();
                return;
            }

            float dist = DistanceToPlayer;
            switch (state)
            {
                case WardenState.Patrol: TickPatrol(dist); break;
                case WardenState.Alert: TickAlert(dist); break;
                case WardenState.Chase: TickChase(dist); break;
                case WardenState.Charge: TickCharge(dist); break;
                case WardenState.Search: TickSearch(dist); break;
                case WardenState.Return: TickReturn(dist); break;
            }

            if (spriteRenderer != null) spriteRenderer.flipX = !facingRight;
            UpdateVisuals();
            UpdateAnim();
        }

        private void FixedUpdate()
        {
            if (rb == null) return;
            if (dead)
            {
                rb.velocity = Vector2.zero;
                return;
            }

            if (launchTimer > 0f)
            {
                // Preserve the heavy launch velocity; gravity handles the arc.
                rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -24f));
                return;
            }

            if (state == WardenState.Charge && chargePhase == ChargePhase.Dash)
            {
                TickChargeDashFixed();
                return;
            }

            rb.velocity = new Vector2(Mathf.MoveTowards(rb.velocity.x, desiredVX, 40f * Time.fixedDeltaTime), Mathf.Max(rb.velocity.y, -24f));
        }

        private void TickTimers()
        {
            // During the player's attack stance every enemy attack runs at 10% speed.
            float attackDelta = Time.deltaTime * CombatStanceManager.EnemyAttackSpeedScale;
            cooldownTimer -= attackDelta;
            chargeCooldown -= attackDelta;
            flashTimer -= Time.deltaTime;
            if (hurtTimer > 0f) hurtTimer -= Time.deltaTime;
            if (launchTimer > 0f) launchTimer -= Time.deltaTime;

            if (attackTimer > 0f)
            {
                attackElapsed += attackDelta;
                attackTimer -= attackDelta;
                if (!attackHitDone && attackElapsed >= attackWindup)
                {
                    attackHitDone = true;
                    PerformAttackHit();
                }
                if (attackTimer <= 0f)
                {
                    attackTimer = 0f;
                    float lo = Mathf.Min(attackCooldownMin, attackCooldownMax);
                    float hi = Mathf.Max(attackCooldownMin, attackCooldownMax);
                    cooldownTimer = UnityEngine.Random.Range(lo, hi);
                    if (state == WardenState.Chase) SetState(WardenState.Chase, false);
                }
            }

            if (spriteRenderer != null)
            {
                if (flashTimer > 0f) spriteRenderer.color = new Color(1f, 0.5f, 0.5f, 1f);
                else spriteRenderer.color = Color.white;
            }
        }

        // ------------------------------------------------------------------ states
        private void TickPatrol(float dist)
        {
            if (CanDetect(dist))
            {
                EnterAlert();
                return;
            }

            float target = patrolRightSide ? patrolRight : patrolLeft;
            float dx = target - transform.position.x;
            if (Mathf.Abs(dx) < 0.18f)
            {
                desiredVX = 0f;
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    patrolRightSide = !patrolRightSide;
                    stateTimer = patrolPause;
                }
            }
            else
            {
                MoveHorizontal(Mathf.Sign(dx), patrolSpeed);
            }
        }

        private void TickAlert(float dist)
        {
            desiredVX = 0f;
            FaceTowards(player.transform.position.x);
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f) SetState(WardenState.Chase, false);
        }

        private void TickChase(float dist)
        {
            if (player == null || player.IsDead)
            {
                EnterSearch();
                return;
            }

            lastSeen = player.transform.position;
            aggroTimer = aggroLoseTime;

            if (dist > detectionRadius)
            {
                EnterSearch();
                return;
            }

            if (attackTimer > 0f)
            {
                desiredVX = 0f;
                return;
            }

            FaceTowards(player.transform.position.x);

            if (dist <= attackRange && cooldownTimer <= 0f)
            {
                StartAttack();
                return;
            }

            if (dist >= chargeMinRange && dist <= chargeMaxRange && chargeCooldown <= 0f && cooldownTimer <= 0f)
            {
                EnterCharge();
                return;
            }

            const float stopDistance = 0.85f;
            if (dist > stopDistance)
                MoveHorizontal(Mathf.Sign(player.transform.position.x - transform.position.x), chaseSpeed);
            else
                desiredVX = 0f;
        }

        // ------------------------------------------------------------------ charge attack
        private void EnterCharge()
        {
            if (player == null || player.IsDead)
            {
                EnterSearch();
                return;
            }

            SetState(WardenState.Charge, false);
            chargePhase = ChargePhase.Backstep;
            chargeTimer = chargeBackstepDuration;
            chargeDir = Mathf.Sign(player.transform.position.x - transform.position.x);
            if (Mathf.Approximately(chargeDir, 0f)) chargeDir = facingRight ? 1f : -1f;
            chargeHitDone = false;
            desiredVX = 0f;
            rb.velocity = Vector2.zero;
            FaceTowards(player.transform.position.x);

            float lo = Mathf.Min(chargeCooldownMin, chargeCooldownMax);
            float hi = Mathf.Max(chargeCooldownMin, chargeCooldownMax);
            chargeCooldown = UnityEngine.Random.Range(lo, hi);

            CombatStanceManager.Instance?.NotifyEnemyAttack(this);
            if (sparkSprite != null)
                SpriteFade.Spawn(sparkSprite, (Vector2)transform.position + new Vector2(chargeDir * 0.55f, 1.2f),
                    new Color(1f, 0.55f, 0.18f, 0.95f), 2.5f, 0.3f, 28);
            if (GameManager.I != null) GameManager.I.Shake(0.13f, 0.18f);
        }

        private void TickCharge(float dist)
        {
            if (player == null || player.IsDead)
            {
                EnterSearch();
                return;
            }

            FaceTowards(player.transform.position.x);
            float dt = Time.deltaTime * Mathf.Max(0.01f, CombatStanceManager.EnemyAttackSpeedScale);

            if (chargePhase == ChargePhase.Backstep)
            {
                // Actively retreat a short step before lunging back in.
                float toPlayer = Mathf.Sign(player.transform.position.x - transform.position.x);
                if (Mathf.Approximately(toPlayer, 0f)) toPlayer = facingRight ? 1f : -1f;
                MoveHorizontal(-toPlayer, chargeBackstepSpeed);
                chargeTimer -= dt;
                if (chargeTimer <= 0f)
                {
                    desiredVX = 0f;
                    chargePhase = ChargePhase.Windup;
                    chargeTimer = chargeWindup;
                    FaceTowards(player.transform.position.x);
                    if (sparkSprite != null)
                        SpriteFade.Spawn(sparkSprite, (Vector2)transform.position + Vector2.up * 1.2f,
                            new Color(1f, 0.62f, 0.2f, 0.95f), 2.3f, 0.24f, 28);
                }
            }
            else if (chargePhase == ChargePhase.Windup)
            {
                chargeTimer -= dt;
                if (chargeTimer <= 0f) BeginChargeDash();
            }
            else if (chargePhase == ChargePhase.Dash)
            {
                chargeDashTimer -= dt;
                if (chargeDashTimer <= 0f) EndChargeDash();
            }
            else if (chargePhase == ChargePhase.Recovery)
            {
                chargeTimer -= dt;
                if (chargeTimer <= 0f)
                {
                    chargePhase = ChargePhase.None;
                    SetState(WardenState.Chase, false);
                }
            }
        }

        private void BeginChargeDash()
        {
            if (player == null || player.IsDead)
            {
                EnterSearch();
                return;
            }

            chargeDir = Mathf.Sign(player.transform.position.x - transform.position.x);
            if (Mathf.Approximately(chargeDir, 0f)) chargeDir = facingRight ? 1f : -1f;
            chargeTargetX = player.transform.position.x - chargeDir * 0.85f;
            chargePhase = ChargePhase.Dash;
            chargeDashTimer = chargeMaxDashTime;
            chargeHitDone = false;
            chargeTrailTimer = 0f;
            desiredVX = 0f;
            rb.velocity = new Vector2(chargeDir * chargeSpeed * CombatStanceManager.EnemyMoveSpeedScale, 0f);
            if (sparkSprite != null)
                SpriteFade.Spawn(sparkSprite, (Vector2)transform.position + Vector2.up * 1.2f,
                    new Color(1f, 0.68f, 0.25f, 0.9f), 2.1f, 0.22f, 28);
        }

        private void TickChargeDashFixed()
        {
            if (player == null || player.IsDead)
            {
                EndChargeDash();
                return;
            }

            float speed = chargeSpeed * CombatStanceManager.EnemyMoveSpeedScale;
            rb.velocity = new Vector2(chargeDir * speed, Mathf.Max(rb.velocity.y, -24f));

            if (!CanStep(chargeDir))
            {
                EndChargeDash();
                return;
            }

            if (!chargeHitDone)
            {
                Vector2 p = (Vector2)player.transform.position + Vector2.up * 0.9f;
                Vector2 e = (Vector2)transform.position + Vector2.up * 1.1f;
                if (Mathf.Abs(p.x - e.x) <= 1.0f && Mathf.Abs(p.y - e.y) <= 1.3f)
                {
                    chargeHitDone = true;
                    PerformChargeHit();
                    EndChargeDash();
                    return;
                }
            }

            if ((chargeDir > 0f && transform.position.x >= chargeTargetX) ||
                (chargeDir < 0f && transform.position.x <= chargeTargetX))
            {
                EndChargeDash();
                return;
            }

            chargeTrailTimer -= Time.fixedDeltaTime;
            if (chargeTrailTimer <= 0f)
            {
                chargeTrailTimer = 0.045f;
                if (dustSprite != null)
                    SpriteFade.Spawn(dustSprite, (Vector2)transform.position + new Vector2(-chargeDir * 0.3f, 0.25f),
                        new Color(1f, 0.62f, 0.35f, 0.55f), 1.1f, 0.32f, 17);
            }
        }

        private void PerformChargeHit()
        {
            if (player == null) return;
            if (!player.TryBlock(transform.position, false, this))
            {
                player.TakeDamage(chargeDamage, transform.position, 11f);
                if (sparkSprite != null)
                    SpriteFade.Spawn(sparkSprite, (Vector2)player.transform.position + Vector2.up * 1.1f,
                        new Color(1f, 0.35f, 0.22f, 1f), 2.4f, 0.28f, 28);
                if (GameManager.I != null)
                {
                    GameManager.I.HitStop(0.06f);
                    GameManager.I.Shake(0.4f, 0.3f);
                }
            }
        }

        private void EndChargeDash()
        {
            chargePhase = ChargePhase.Recovery;
            chargeTimer = chargeRecovery;
            chargeDashTimer = 0f;
            desiredVX = 0f;
            rb.velocity = Vector2.zero;
        }

        private void CancelCharge()
        {
            bool wasCharging = state == WardenState.Charge;
            chargePhase = ChargePhase.None;
            chargeDashTimer = 0f;
            chargeTimer = 0f;
            desiredVX = 0f;
            if (wasCharging)
                SetState(WardenState.Chase, false);
        }

        /// <summary>Small non-damaging horizontal recoil used by the player's perfect block.</summary>
        public void ApplyBlockRecoil(float dir)
        {
            if (dead) return;
            CancelCharge();
            attackTimer = 0f;
            attackElapsed = 0f;
            attackHitDone = true;
            cooldownTimer = Mathf.Max(cooldownTimer, 0.18f);
            desiredVX = 0f;
            rb.velocity = new Vector2(dir * 5f, rb.velocity.y);
            if (sparkSprite != null)
                SpriteFade.Spawn(sparkSprite, (Vector2)transform.position + Vector2.up * 1.4f,
                    new Color(0.55f, 0.85f, 1f, 0.9f), 1.8f, 0.24f, 28);
        }

        private void TickSearch(float dist)
        {
            if (CanDetect(dist))
            {
                SetState(WardenState.Chase, false);
                aggroTimer = aggroLoseTime;
                return;
            }

            aggroTimer -= Time.deltaTime;
            if (aggroTimer <= 0f)
            {
                aggroTimer = 0f;
                SetState(WardenState.Return, false);
                return;
            }

            if (searchFallback)
            {
                SearchWander();
                return;
            }

            float dx = lastSeen.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.6f)
            {
                float dir = Mathf.Sign(dx);
                // If the last-seen point is across a pit, a low platform or a wall,
                // switch to a visible patrol-area search instead of freezing at the
                // obstacle for the full 10 seconds.
                if (CanStep(dir))
                {
                    MoveHorizontal(dir, searchSpeed);
                }
                else
                {
                    searchFallback = true;
                    SearchWander();
                }
            }
            else
            {
                // Reached the last-seen spot: keep moving through the patrol area.
                searchFallback = true;
                SearchWander();
            }
        }

        /// <summary>Patrol-area wander used when the last-seen point is reached or unreachable.</summary>
        private void SearchWander()
        {
            float center = (patrolLeft + patrolRight) * 0.5f;
            float dir;
            if (Mathf.Abs(center - transform.position.x) > 0.35f)
                dir = Mathf.Sign(center - transform.position.x);
            else
                dir = searchWanderDir;

            if (dir > 0f && transform.position.x > patrolRight - 0.35f) dir = -1f;
            if (dir < 0f && transform.position.x < patrolLeft + 0.35f) dir = 1f;
            searchWanderDir = dir;

            if (!CanStep(dir))
            {
                dir = -dir;
                searchWanderDir = dir;
                if (!CanStep(dir))
                {
                    desiredVX = 0f;
                    return;
                }
            }
            MoveHorizontal(dir, searchSpeed);
        }

        /// <summary>True when the next step is clear of walls and has ground under it.</summary>
        private bool CanStep(float dir)
        {
            if (Mathf.Abs(dir) < 0.01f) return false;
            return !WallAhead(dir) && GroundAhead(dir) && HeadClear(dir);
        }

        /// <summary>
        /// The Warden is tall; a floor-level wall ray cannot see a low platform
        /// above his head. This box cast prevents him from pushing into a ledge
        /// that physically blocks his 2.2-unit collider.
        /// </summary>
        private bool HeadClear(float dir)
        {
            Vector2 center = (Vector2)transform.position + new Vector2(dir * 0.16f, 1.1f);
            Vector2 size = new Vector2(0.84f, 2.04f);
            RaycastHit2D hit = Physics2D.BoxCast(center, size, 0f, new Vector2(dir, 0f), 0.12f, groundMask);
            return hit.collider == null;
        }

        private void TickReturn(float dist)
        {
            if (CanDetect(dist))
            {
                EnterAlert();
                return;
            }

            float centerX = (patrolLeft + patrolRight) * 0.5f;
            float dx = centerX - transform.position.x;
            if (Mathf.Abs(dx) < 0.3f)
            {
                desiredVX = 0f;
                SetState(WardenState.Patrol, false);
                if (patrolRightSide) stateTimer = patrolPause;
            }
            else
            {
                MoveHorizontal(Mathf.Sign(dx), returnSpeed);
            }
        }

        private void EnterAlert()
        {
            SetState(WardenState.Alert, false);
            stateTimer = 0.42f;
            desiredVX = 0f;
            if (player != null) FaceTowards(player.transform.position.x);
            if (GameManager.I != null) GameManager.I.Shake(0.08f, 0.12f);
        }

        private void EnterSearch()
        {
            SetState(WardenState.Search, false);
            aggroTimer = aggroLoseTime;
            desiredVX = 0f;
            searchFallback = false;
            chargePhase = ChargePhase.None;
            chargeDashTimer = 0f;
            if (player != null) lastSeen = player.transform.position;
        }

        private void SetState(WardenState next, bool silent)
        {
            if (state == next && !silent) return;
            WardenState previous = state;
            state = next;
            if (next == WardenState.Alert) stateTimer = 0.42f;
            if (next == WardenState.Search) aggroTimer = aggroLoseTime;
            if (next != WardenState.Chase && next != WardenState.Search) aggroTimer = 0f;
            if (previous != next) StateChanged?.Invoke(next);
        }

        private bool CanDetect(float dist)
        {
            if (player == null || player.IsDead) return false;
            return dist <= detectionRadius;
        }

        private void FaceTowards(float worldX)
        {
            if (Mathf.Abs(worldX - transform.position.x) < 0.05f) return;
            facingRight = worldX > transform.position.x;
            if (spriteRenderer != null) spriteRenderer.flipX = !facingRight;
        }

        // ------------------------------------------------------------------ movement
        private void MoveHorizontal(float dir, float speed)
        {
            if (Mathf.Abs(dir) < 0.01f)
            {
                desiredVX = 0f;
                return;
            }
            facingRight = dir > 0f;
            if (spriteRenderer != null) spriteRenderer.flipX = !facingRight;

            if (!CanStep(dir))
            {
                desiredVX = 0f;
                return;
            }
            desiredVX = dir * speed * CombatStanceManager.EnemyMoveSpeedScale;
        }

        private bool WallAhead(float dir)
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 1.1f;
            RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(dir, 0f), 0.55f, groundMask);
            return hit.collider != null;
        }

        private bool GroundAhead(float dir)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(dir * 0.52f, 0.12f);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 1.0f, groundMask);
            return hit.collider != null;
        }

        // ------------------------------------------------------------------ combat
        private void StartAttack()
        {
            CombatStanceManager.Instance?.NotifyEnemyAttack(this);
            attackTimer = attackWindup + attackRecovery;
            attackElapsed = 0f;
            attackHitDone = false;
            desiredVX = 0f;
            if (animator != null && animator.HasClip("attack")) animator.Play("attack", true);
            if (GameManager.I != null) GameManager.I.Shake(0.05f, 0.1f);
        }

        private void PerformAttackHit()
        {
            Vector2 center = (Vector2)transform.position + new Vector2((facingRight ? 1f : -1f) * attackBoxOffsetX, attackBoxOffsetY);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, attackBoxSize, 0f, playerMask);
            for (int i = 0; i < hits.Length; i++)
            {
                PlayerController p = hits[i].GetComponentInParent<PlayerController>();
                if (p != null)
                {
                    if (p.TryBlock(transform.position, false, this))
                        break;
                    p.TakeDamage(attackDamage, transform.position, 8f);
                    if (sparkSprite != null)
                        SpriteFade.Spawn(sparkSprite, new Vector3(center.x, center.y, 0f), new Color(1f, 0.35f, 0.25f, 1f), 2f, 0.26f, 27);
                    if (GameManager.I != null)
                    {
                        GameManager.I.HitStop(0.05f);
                        GameManager.I.Shake(0.35f, 0.25f);
                    }
                    break;
                }
            }
        }

        /// <summary>Heavy D-dash slash hit: same feedback as a normal hit plus a real launch.</summary>
        public void TakeDashSlashHit(int amount, Vector2 source)
        {
            if (dead) return;
            TakeDamage(amount, source, true);
            if (dead) return;

            float dir = Mathf.Sign(transform.position.x - source.x);
            if (Mathf.Approximately(dir, 0f)) dir = facingRight ? 1f : -1f;

            launchTimer = 0.5f;
            hurtTimer = 0.5f;
            flashTimer = 0.12f;
            desiredVX = 0f;
            rb.velocity = new Vector2(dir * 9f, 6.5f);
            if (animator != null) animator.Play("hurt", true);
        }

        public void TakeDamage(int amount, Vector2 source, bool heavy = false)
        {
            if (dead) return;
            health = Mathf.Max(0, health - amount);
            hurtTimer = 0.22f;
            flashTimer = 0.12f;
            attackTimer = 0f;
            attackElapsed = 0f;
            CancelCharge();
            float dir = Mathf.Sign(transform.position.x - source.x);
            if (Mathf.Approximately(dir, 0f)) dir = 1f;
            rb.velocity = new Vector2(dir * (heavy ? 4.2f : 2.8f), 3.4f);
            if (animator != null) animator.Play("hurt", true);
            if (sparkSprite != null)
                SpriteFade.Spawn(sparkSprite, (Vector2)transform.position + new Vector2(0f, 1.3f), new Color(1f, 0.88f, 0.55f, 1f), 2.2f, 0.28f, 28);

            if (health <= 0)
            {
                Die();
                return;
            }

            if (state == WardenState.Patrol || state == WardenState.Return || state == WardenState.Search)
                EnterAlert();
            else if (state == WardenState.Chase)
                cooldownTimer = Mathf.Max(cooldownTimer, 0.2f);
        }

        private void Die()
        {
            dead = true;
            state = WardenState.Dead;
            StateChanged?.Invoke(state);
            aggroTimer = 0f;
            attackTimer = 0f;
            launchTimer = 0f;
            CancelCharge();
            desiredVX = 0f;
            rb.velocity = Vector2.zero;
            rb.simulated = false;
            if (body != null) body.enabled = false;
            if (animator != null) animator.Play("death", true);
            if (GameManager.I != null)
            {
                GameManager.I.HitStop(0.11f);
                GameManager.I.Shake(0.5f, 0.45f);
            }
            if (dustSprite != null)
            {
                for (int i = 0; i < 4; i++)
                    SpriteFade.Spawn(dustSprite, (Vector2)transform.position + new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.3f, 1.8f)), new Color(0.7f, 0.2f, 0.2f, 0.7f), 1.2f, 0.7f, 27);
            }
        }

        /// <summary>Called when the player dies: encounter resets cleanly.</summary>
        public void ResetEncounter()
        {
            if (dead) return; // killed Wardens stay dead
            dead = false;
            health = maxHealth;
            transform.position = new Vector3(spawnPosition.x, spawnPosition.y, transform.position.z);
            if (rb != null)
            {
                rb.simulated = true;
                rb.velocity = Vector2.zero;
            }
            if (body != null) body.enabled = true;
            if (animator != null) animator.Play("idle", true);
            SetState(WardenState.Patrol, true);
            patrolRightSide = true;
            aggroTimer = 0f;
            attackTimer = 0f;
            launchTimer = 0f;
            CancelCharge();
            chargeCooldown = UnityEngine.Random.Range(1.2f, 2.5f);
            hurtTimer = 0f;
        }

        /// <summary>Optional hard aggro used by debug tooling.</summary>
        public void ForceAggro()
        {
            if (dead) return;
            SetState(WardenState.Chase, false);
            aggroTimer = aggroLoseTime;
        }

        // ------------------------------------------------------------------ visuals
        private void CreateAlertIcon()
        {
            if (healthBar == null && whiteSprite != null)
            {
                GameObject barGo = new GameObject("HealthBar");
                barGo.transform.SetParent(transform, false);
                barGo.transform.localPosition = new Vector3(0f, -0.28f, 0f);
                healthBar = barGo.transform;

                GameObject bgGo = new GameObject("BG");
                bgGo.transform.SetParent(healthBar, false);
                bgGo.transform.localScale = new Vector3(4.2f, 0.52f, 1f);
                SpriteRenderer bg = bgGo.AddComponent<SpriteRenderer>();
                bg.sprite = whiteSprite;
                bg.color = new Color(0.03f, 0.03f, 0.05f, 0.92f);
                bg.sortingOrder = 17;

                GameObject fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(healthBar, false);
                fillGo.transform.localScale = new Vector3(HealthBarScale, 0.36f, 1f);
                healthFill = fillGo.transform;
                SpriteRenderer fill = fillGo.AddComponent<SpriteRenderer>();
                fill.sprite = whiteSprite;
                fill.color = new Color(0.88f, 0.14f, 0.2f, 1f);
                fill.sortingOrder = 18;
            }
        }

        private void CreateParryMark()
        {
            if (parryMarkSprite == null) return;
            parryMark = new GameObject("ParryMark", typeof(RectTransform), typeof(Canvas));
            parryMark.transform.SetParent(transform, false);
            parryMark.transform.localPosition = new Vector3(0f, 3.25f, 0f);
            parryMark.transform.localScale = Vector3.one * 0.1f;
            Canvas canvas = parryMark.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 23;
            RectTransform root = parryMark.GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(16f, 24f);

            GameObject baseGo = new GameObject("Base", typeof(RectTransform), typeof(Image));
            baseGo.transform.SetParent(parryMark.transform, false);
            RectTransform baseRt = baseGo.GetComponent<RectTransform>();
            baseRt.anchorMin = Vector2.zero;
            baseRt.anchorMax = Vector2.one;
            baseRt.offsetMin = Vector2.zero;
            baseRt.offsetMax = Vector2.zero;
            Image baseImage = baseGo.GetComponent<Image>();
            baseImage.sprite = parryMarkSprite;
            baseImage.color = new Color(0.82f, 0.84f, 0.9f, 1f);
            baseImage.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(parryMark.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            parryFill = fillGo.GetComponent<Image>();
            parryFill.sprite = parryMarkSprite;
            parryFill.type = Image.Type.Filled;
            parryFill.fillMethod = Image.FillMethod.Vertical;
            parryFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            parryFill.fillAmount = 0f;
            parryFill.color = new Color(1f, 0.58f, 0.1f, 1f);
            parryFill.raycastTarget = false;

            parryMark.SetActive(false);
        }

        private void UpdateParryMark()
        {
            if (parryMark == null || parryFill == null) return;
            CombatStanceManager manager = CombatStanceManager.Instance;
            float t = MeleeTimeToHit;
            bool show = !dead && manager != null && manager.Stance == CombatStance.Defense &&
                        t > 0f && t <= 0.6f;
            parryMark.SetActive(show);
            if (!show) return;

            float perfect = Mathf.Max(0.01f, manager.PerfectWindow);
            float progress = t <= perfect ? 1f : Mathf.InverseLerp(0.6f, perfect, t);
            parryFill.fillAmount = Mathf.Clamp01(progress);
        }

        private void UpdateVisuals()
        {
            UpdateParryMark();

            if (healthBar != null)
            {
                healthBar.gameObject.SetActive(!dead);
                if (!dead && healthFill != null)
                {
                    float ratio = maxHealth > 0 ? Mathf.Clamp01((float)health / maxHealth) : 0f;
                    healthFill.localScale = new Vector3(HealthBarScale * ratio, 0.36f, 1f);
                    healthFill.localPosition = new Vector3(-HealthBarWidth * 0.5f + HealthBarWidth * ratio * 0.5f, 0f, 0f);
                }
            }
        }

        private void UpdateAnim()
        {
            if (animator == null) return;
            animator.speedMultiplier = dead ? 1f : CombatStanceManager.EnemyAnimationSpeedScale;
            if (dead)
            {
                animator.Play("death");
                return;
            }
            if (hurtTimer > 0f)
            {
                animator.Play("hurt");
                return;
            }
            if (attackTimer > 0f)
            {
                animator.Play("attack");
                return;
            }
            if (state == WardenState.Alert)
            {
                animator.Play("alert");
                return;
            }
            if (state == WardenState.Charge)
            {
                if (chargePhase == ChargePhase.Windup) animator.Play("attack");
                else if (chargePhase == ChargePhase.Dash || chargePhase == ChargePhase.Backstep) animator.Play("walk");
                else animator.Play("idle");
                return;
            }
            if (Mathf.Abs(rb.velocity.x) > 0.2f)
            {
                animator.Play("walk");
                return;
            }
            animator.Play("idle");
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.9f, 0.5f);
            Gizmos.DrawWireSphere((Vector2)transform.position + Vector2.up * 0.9f, detectionRadius);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere((Vector2)transform.position + Vector2.up * 0.9f, attackRange);
            Gizmos.color = Color.red;
            Vector3 c = (Vector2)transform.position + new Vector2((facingRight ? 1f : -1f) * attackBoxOffsetX, attackBoxOffsetY);
            Gizmos.DrawWireCube(c, new Vector3(attackBoxSize.x, attackBoxSize.y, 0f));
        }
    }
}
