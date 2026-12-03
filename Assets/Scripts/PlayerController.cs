using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ashfall
{
    public enum WeaponType { Katana, Chain, Hammer, Bow }

    /// <summary>
    /// Dead-Cells-flavoured 2D platformer controller: A/D move, W jump, J / LMB slash.
    /// Includes coyote time, jump buffering, variable jump height and short i-frames.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float moveSpeed = 7.2f;
        public float acceleration = 95f;
        public float deceleration = 120f;
        public float airControl = 0.72f;
        public float jumpVelocity = 15.8f;
        public float gravityScale = 3.45f;
        public float fallGravityMultiplier = 1.18f;
        public float maxFallSpeed = 26f;
        public float coyoteTime = 0.12f;
        public float jumpBuffer = 0.13f;

        [Header("Combat")]
        public int maxHealth = 100;
        public int attackDamage = 24;
        public float attackDuration = 0.34f;
        public float hammerAttackDuration = 0.72f;
        public float hammerAttackHitStart = 0.42f;
        public float chainAttackDuration = 0.62f;
        public float chainAttackHitStart = 0.20f;
        public float chainAttackSecondHitStart = 0.42f;
        public float bowAttackIntervalMultiplier = 3.75f;
        public float attackHitStart = 0.08f;
        public float attackHitEnd = 0.20f;
        public float attackCooldown = 0.12f;
        public float katanaAttackInterval = 0.46f;
        public float chainAttackInterval = 0.74f;
        public float hammerAttackInterval = 0.84f;
        public float bowAttackInterval = 1.725f;
        public Vector2 attackBoxSize = new Vector2(1.9f, 1.25f);
        public float attackBoxOffsetX = 0.95f;
        public float attackBoxOffsetY = 1.05f;

        [Header("Defense")]
        public float invincibleTime = 0.95f;
        public float respawnInvincibleTime = 1.4f;
        [Tooltip("How long a normal RMB tap can block incoming hits (was ~0.2s).")]
        public float normalGuardWindow = 0.34f;

        [Header("References")]
        public SpriteAnimator animator;
        public SpriteRenderer spriteRenderer;
        public Sprite slashSprite;
        public Sprite sparkSprite;
        public Sprite dustSprite;
        public SpriteRenderer shieldRenderer;
        public SpriteRenderer heldWeaponRenderer;
        public Sprite heldHammerSprite;
        public Sprite heldBowSprite;
        public Sprite katanaPoseSprite;
        public Sprite[] katanaSlashFrames;
        public Sprite blockGlowSprite;
        public Sprite arrowSprite;
        public Sprite shockwaveSprite;
        public Transform shadow;

        [Header("Weapon")]
        public WeaponType currentWeapon = WeaponType.Katana;

        [Header("Spawn")]
        public Vector2 spawnPoint = new Vector2(7.2f, 3.04f);

        private Rigidbody2D rb;
        private CapsuleCollider2D body;
        private LayerMask groundMask;
        private LayerMask enemyMask;

        private float inputX;
        private bool jumpHeld;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private bool jumpCutApplied;
        private bool grounded;
        private bool wasGrounded;
        private float groundedGrace;
        private float fallSpeedAtLanding;

        private bool facingRight = true;
        private bool dead;
        private int health;
        private float invincibleTimer;
        private float hurtTimer;
        private float flashTimer;
        private bool attacking;
        private float attackTimer;
        private float cooldownTimer;
        private bool attackHitDone;
        private bool attackSecondHitDone;
        private bool guarding;
        private float guardWindow;
        private float perfectTimer;
        private bool perfectQueued;
        private float guardBrokenTimer;
        private float knockbackTimer;
        private float katanaLockTimer;
        private int katanaPoseFrames;
        private bool katanaPosing;
        private Coroutine bowLeapRoutine;
        private Coroutine hammerSpinRoutine;
        private Coroutine chainHookRoutine;

        public bool IsDead => dead;
        public bool IsGuarding => guarding;
        public bool IsHoldingGuard => guarding;
        public WeaponType CurrentWeapon => currentWeapon;
        public int Health => health;
        public int MaxHealth => maxHealth;
        public bool IsGrounded => grounded;
        public bool IsAttacking => attacking;
        public bool IsDirectionalSkillActive { get; private set; }
        public bool WeaponWheelOpen { get; set; }
        public bool FacingRight => facingRight;
        public Vector2 Velocity => rb != null ? rb.velocity : Vector2.zero;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<CapsuleCollider2D>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<SpriteAnimator>();
            rb.gravityScale = gravityScale;
            rb.freezeRotation = true;
            groundMask = LayerMask.GetMask("Ground", "Platform");
            enemyMask = LayerMask.GetMask("Enemy");
            health = maxHealth;
        }

        private void OnEnable()
        {
            dead = false;
            health = maxHealth;
            invincibleTimer = 0f;
        }

        private void Update()
        {
            if (GameManager.I != null && GameManager.I.IsRespawning)
            {
                inputX = 0f;
                SetGuard(false);
                return;
            }

            if (dead)
            {
                SetGuard(false);
                return;
            }

            CombatStanceManager stance = CombatStanceManager.Instance;
            if (stance != null && stance.IsTransitioning)
            {
                inputX = 0f;
                SetGuard(false);
                if (animator != null) animator.Play("idle");
                return;
            }

            ReadInput();
            TickTimers();
            UpdateGuard();
            UpdateVisuals();
            if (katanaPoseFrames > 0) katanaPoseFrames--;
        }

        private void FixedUpdate()
        {
            if (dead || (GameManager.I != null && GameManager.I.IsRespawning))
            {
                if (rb != null) rb.velocity = new Vector2(0f, rb.velocity.y);
                return;
            }

            if (IsDirectionalSkillActive)
            {
                // Fixed ballistic leap: keep gravity and horizontal launch velocity untouched.
                rb.gravityScale = gravityScale;
                rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -maxFallSpeed));
                return;
            }

            CombatStanceManager stance = CombatStanceManager.Instance;
            if (stance != null && stance.IsTransitioning)
            {
                if (rb != null) rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, -maxFallSpeed));
                return;
            }

            // While being knocked back, keep the launch velocity and suppress air control/jump.
            if (knockbackTimer > 0f)
            {
                rb.gravityScale = rb.velocity.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;
                rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -maxFallSpeed));
                return;
            }

            if (katanaLockTimer > 0f)
            {
                rb.velocity = new Vector2(0f, Mathf.Max(rb.velocity.y, -maxFallSpeed));
                return;
            }

            grounded = CheckGrounded();
            if (grounded)
            {
                coyoteTimer = coyoteTime;
                groundedGrace = 0.08f;
            }
            else
            {
                coyoteTimer -= Time.fixedDeltaTime;
                groundedGrace -= Time.fixedDeltaTime;
            }

            // Jump (buffered + coyote)
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpVelocity);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                jumpCutApplied = false;
                grounded = false;
                SpawnDust(1);
            }

            // Horizontal movement
            float target = inputX * moveSpeed;
            float rate = Mathf.Abs(target) > 0.01f ? acceleration : deceleration;
            if (!grounded) rate *= airControl;
            rb.velocity = new Vector2(Mathf.MoveTowards(rb.velocity.x, target, rate * Time.fixedDeltaTime), rb.velocity.y);

            // Better falling feel
            if (rb.velocity.y < 0f)
                rb.gravityScale = gravityScale * fallGravityMultiplier;
            else
                rb.gravityScale = gravityScale;

            rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -maxFallSpeed));

            // Landing
            if (grounded && !wasGrounded)
            {
                fallSpeedAtLanding = Mathf.Abs(rb.velocity.y);
                if (fallSpeedAtLanding > 8f)
                {
                    SpawnDust(2);
                    if (GameManager.I != null) GameManager.I.Shake(0.06f, 0.12f);
                }
            }
            wasGrounded = grounded;
        }

        private void ReadInput()
        {
            inputX = 0f;
            if (IsDirectionalSkillActive)
            {
                jumpHeld = false;
                return;
            }
            if (katanaLockTimer > 0f)
            {
                jumpHeld = false;
                return;
            }
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) inputX -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) inputX += 1f;

            jumpHeld = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Space))
                jumpBufferTimer = jumpBuffer;

            if (jumpBufferTimer <= 0f && !jumpHeld && rb.velocity.y > 0f && !jumpCutApplied)
            {
                rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * 0.52f);
                jumpCutApplied = true;
            }

            if (inputX > 0.01f) facingRight = true;
            else if (inputX < -0.01f) facingRight = false;

            bool canAttack = CombatStanceManager.Instance == null ||
                             (CombatStanceManager.Instance.Stance != CombatStance.Defense &&
                              CombatStanceManager.Instance.Stance != CombatStance.Transition);
            if (canAttack && (Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0)) && cooldownTimer <= 0f)
                StartAttack();
        }

        private void TickTimers()
        {
            jumpBufferTimer -= Time.deltaTime;
            cooldownTimer -= Time.deltaTime;
            invincibleTimer -= Time.deltaTime;
            hurtTimer -= Time.deltaTime;
            flashTimer -= Time.deltaTime;
            knockbackTimer -= Time.deltaTime;
            katanaLockTimer -= Time.deltaTime;

            if (attacking)
            {
                attackTimer -= Time.deltaTime;
                float activeDuration = currentWeapon == WeaponType.Hammer ? hammerAttackDuration
                    : currentWeapon == WeaponType.Chain ? chainAttackDuration
                    : attackDuration;
                float hitStart = currentWeapon == WeaponType.Hammer ? hammerAttackHitStart
                    : currentWeapon == WeaponType.Chain ? chainAttackHitStart
                    : attackHitStart;
                float elapsed = activeDuration - attackTimer;
                // No upper bound: a long editor/test frame should not silently skip the hit.
                if (!attackHitDone && elapsed >= hitStart)
                {
                    attackHitDone = true;
                    PerformAttackHit(0);
                }
                if (currentWeapon == WeaponType.Chain && !attackSecondHitDone &&
                    elapsed >= chainAttackSecondHitStart)
                {
                    attackSecondHitDone = true;
                    PerformAttackHit(1);
                }
                if (attackTimer <= 0f)
                {
                    attacking = false;
                    float interval = currentWeapon == WeaponType.Hammer ? hammerAttackInterval
                        : currentWeapon == WeaponType.Chain ? chainAttackInterval
                        : currentWeapon == WeaponType.Bow ? bowAttackInterval
                        : katanaAttackInterval;
                    cooldownTimer = Mathf.Max(0f, interval - activeDuration);
                }
            }

            if (spriteRenderer != null)
            {
                if (flashTimer > 0f)
                    spriteRenderer.color = new Color(1f, 0.45f, 0.45f, 1f);
                else if (invincibleTimer > 0f)
                {
                    float a = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 34f));
                    spriteRenderer.color = new Color(1f, 1f, 1f, a);
                }
                else
                    spriteRenderer.color = Color.white;
            }
        }

        private void StartAttack()
        {
            if (dead || katanaLockTimer > 0f || WeaponWheelOpen) return;
            CombatStanceManager manager = CombatStanceManager.Instance;
            if (manager != null && (manager.Stance == CombatStance.Defense || manager.IsTransitioning)) return;
            manager?.NotifyPlayerAttack(this);
            attacking = true;
            attackTimer = currentWeapon == WeaponType.Hammer ? hammerAttackDuration
                : currentWeapon == WeaponType.Chain ? chainAttackDuration
                : attackDuration;
            attackHitDone = false;
            attackSecondHitDone = false;
            string clipName = "attack";
            if (animator != null)
            {
                if (currentWeapon == WeaponType.Katana && animator.HasClip("katana_attack"))
                    clipName = "katana_attack";
                else if (currentWeapon == WeaponType.Hammer && animator.HasClip("hammer_attack"))
                    clipName = "hammer_attack";
                else if (currentWeapon == WeaponType.Chain && animator.HasClip("chain_attack"))
                    clipName = "chain_attack";
            }
            if (animator != null && animator.HasClip(clipName)) animator.Play(clipName, true);
        }

        private void PerformAttackHit(int stage)
        {
            Vector2 forward = new Vector2(facingRight ? 1f : -1f, 0f);
            bool landed = false;

            switch (currentWeapon)
            {
                case WeaponType.Chain:
                {
                    // Stage 0: downward chop; stage 1: upward scoop.
                    float height = stage == 0 ? 0.75f : 1.45f;
                    Vector2 center = (Vector2)transform.position + new Vector2(forward.x * 1.55f, height);
                    int hits = HitEnemiesInBox(center, new Vector2(3.2f, 1.8f), 14, true);
                    landed = hits > 0;
                    break;
                }
                case WeaponType.Hammer:
                {
                    Vector2 center = (Vector2)transform.position + new Vector2(forward.x * 1.1f, 0.55f);
                    int hits = HitEnemiesInCircle(center, 3.3f, 30);
                    landed = hits > 0;
                    SpawnShockwave();
                    if (GameManager.I != null)
                    {
                        GameManager.I.HitStop(0.07f);
                        GameManager.I.Shake(0.4f, 0.28f);
                    }
                    break;
                }
                case WeaponType.Bow:
                {
                    FireArrows(1, 12);
                    landed = false;
                    break;
                }
                case WeaponType.Katana:
                {
                    // Ordinary katana follow-up: a straightforward slash, no dash or 3-frame pose.
                    Vector2 center = (Vector2)transform.position + new Vector2(forward.x * 1.15f, 1.05f);
                    int hits = HitEnemiesInBox(center, new Vector2(2.2f, 1.3f), 22, true);
                    landed = hits > 0;
                    // The held katana itself is the attack; no old sword slash sprite.
                    break;
                }
                default:
                {
                    Vector2 center = (Vector2)transform.position + new Vector2(forward.x * attackBoxOffsetX, attackBoxOffsetY);
                    int hits = HitEnemiesInBox(center, attackBoxSize, attackDamage, true);
                    landed = hits > 0;
                    SpawnSlash(center, new Color(1f, 1f, 1f, 0.95f), 0.95f, !facingRight);
                    break;
                }
            }

            if (sparkSprite != null && landed)
            {
                Vector3 p = (Vector2)transform.position + new Vector2(forward.x * 1.1f, 1.1f);
                SpriteFade.Spawn(sparkSprite, p, new Color(1f, 0.9f, 0.6f, 1f), 1.7f, 0.22f, 27);
            }
            if (landed && GameManager.I != null)
            {
                GameManager.I.HitStop(0.05f);
                GameManager.I.Shake(0.16f, 0.14f);
            }
        }

        private int HitEnemiesInBox(Vector2 center, Vector2 size, int damage, bool heavy)
        {
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, enemyMask);
            HashSet<EnemyWarden> distinct = new HashSet<EnemyWarden>();
            int count = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyWarden w = hits[i].GetComponentInParent<EnemyWarden>();
                if (w != null && distinct.Add(w))
                {
                    w.TakeDamage(damage, transform.position, heavy);
                    count++;
                }
            }
            return count;
        }

        private int HitEnemiesInCircle(Vector2 center, float radius, int damage)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyMask);
            HashSet<EnemyWarden> distinct = new HashSet<EnemyWarden>();
            int count = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyWarden w = hits[i].GetComponentInParent<EnemyWarden>();
                if (w != null && distinct.Add(w))
                {
                    w.TakeDamage(damage, transform.position, true);
                    count++;
                }
            }
            return count;
        }

        private void SpawnSlash(Vector2 center, Color color, float scale, bool faceLeft)
        {
            if (slashSprite == null) return;
            SpriteFade.Spawn(slashSprite, new Vector3(center.x, center.y, 0f), color, scale, 0.18f, 26, faceLeft);
        }

        private void SpawnShockwave()
        {
            if (shockwaveSprite == null) return;
            SpriteFade.Spawn(shockwaveSprite, (Vector2)transform.position + Vector2.up * 0.35f,
                new Color(1f, 0.92f, 0.75f, 0.95f), 1.35f, 0.35f, 28);
        }

        private void StartChainHook()
        {
            if (chainHookRoutine != null) StopCoroutine(chainHookRoutine);
            chainHookRoutine = StartCoroutine(ChainHookRoutine());
        }

        private IEnumerator ChainHookRoutine()
        {
            IsDirectionalSkillActive = true;
            currentWeapon = WeaponType.Chain;
            attacking = false;
            rb.velocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
            if (animator != null && animator.HasClip("chain_special"))
                animator.Play("chain_special", true);

            EnemyWarden target = FindNearestEnemyInRange(5f, 20f);
            Vector2 start = transform.position;
            Vector2 apex = start + Vector2.up * 2.7f;
            LineRenderer tether = null;

            if (target != null)
            {
                facingRight = target.transform.position.x >= start.x;
                if (spriteRenderer != null) spriteRenderer.flipX = !facingRight;
                tether = CreateChainTether();
                yield return MoveSelf(start, apex, 0.17f);
                // throw / taut
                yield return MoveSelf(apex, apex + Vector2.up * 0.12f, 0.09f, tether, target);
                target.TakeDamage(20, transform.position, true);
                invincibleTimer = Mathf.Max(invincibleTimer, 0.5f);
                float side = Mathf.Sign(start.x - target.transform.position.x);
                if (Mathf.Approximately(side, 0f)) side = facingRight ? -1f : 1f;
                Vector2 pullPoint = new Vector2(target.transform.position.x + side * 2.1f,
                                                target.transform.position.y + 2.4f);
                yield return MoveSelf(apex, pullPoint, 0.30f, tether, target);
                Vector2 land = new Vector2(target.transform.position.x + side * 1.35f, target.transform.position.y);
                yield return MoveSelf(pullPoint, land, 0.16f, tether, target);
            }
            else
            {
                // No valid target: still show the jump and return to the original spot.
                yield return MoveSelf(start, apex, 0.20f);
                yield return new WaitForSeconds(0.18f);
                yield return MoveSelf(apex, start, 0.20f);
            }

            if (tether != null) Destroy(tether.gameObject);
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.velocity = Vector2.zero;
            IsDirectionalSkillActive = false;
            chainHookRoutine = null;
            if (animator != null) animator.Play("idle", true);
        }

        private IEnumerator MoveSelf(Vector2 from, Vector2 to, float duration,
                                     LineRenderer tether = null, EnemyWarden target = null)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                k = k * k * (3f - 2f * k);
                transform.position = Vector3.Lerp(from, to, k);
                if (tether != null && target != null)
                    UpdateChainTether(tether, (Vector2)transform.position + Vector2.up * 1.15f,
                        (Vector2)target.transform.position + Vector2.up * 1.2f);
                yield return null;
            }
            transform.position = to;
        }

        private LineRenderer CreateChainTether()
        {
            GameObject go = new GameObject("ChainTether");
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 18;
            line.widthMultiplier = 0.07f;
            line.sortingOrder = 29;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = new Color(0.95f, 0.82f, 0.48f, 0.95f);
            line.endColor = new Color(0.72f, 0.78f, 0.9f, 0.95f);
            return line;
        }

        private void UpdateChainTether(LineRenderer line, Vector2 from, Vector2 to)
        {
            if (line == null) return;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (float)(line.positionCount - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * 0.28f;
                line.SetPosition(i, p);
            }
        }

        private EnemyWarden FindNearestEnemyInRange(float minDistance, float maxDistance)
        {
            EnemyWarden[] all = FindObjectsOfType<EnemyWarden>();
            EnemyWarden best = null;
            float bestDist = maxDistance;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].IsDead) continue;
                float d = Vector2.Distance(transform.position, all[i].transform.position);
                if (d >= minDistance && d <= bestDist)
                {
                    bestDist = d;
                    best = all[i];
                }
            }
            return best;
        }

        private void StartHammerSpin()
        {
            if (hammerSpinRoutine != null) StopCoroutine(hammerSpinRoutine);
            hammerSpinRoutine = StartCoroutine(HammerSpinRoutine());
        }

        private IEnumerator HammerSpinRoutine()
        {
            IsDirectionalSkillActive = true;
            currentWeapon = WeaponType.Hammer;
            attacking = false;
            attackTimer = 0f;
            rb.velocity = Vector2.zero;
            if (animator != null && animator.HasClip("hammer_spin"))
                animator.Play("hammer_spin", true);

            // Damage and projectile clear happen during the first turn, then the
            // sequence finishes its second turn before Attack control resumes.
            yield return new WaitForSeconds(0.30f);
            HitEnemiesInCircle((Vector2)transform.position + Vector2.up * 0.9f, 4.2f, 30);
            ClearEnemyProjectilesInRadius(transform.position, 7f);
            if (GameManager.I != null)
            {
                GameManager.I.HitStop(0.05f);
                GameManager.I.Shake(0.45f, 0.35f);
            }
            yield return new WaitForSeconds(0.43f);
            IsDirectionalSkillActive = false;
            hammerSpinRoutine = null;
            if (animator != null) animator.Play("idle", true);
        }

        private void ClearEnemyProjectilesInRadius(Vector2 center, float radius)
        {
            Projectile[] all = FindObjectsOfType<Projectile>();
            for (int i = 0; i < all.Length; i++)
            {
                Projectile p = all[i];
                if (p == null || p.team != ProjectileTeam.Enemy) continue;
                if (Vector2.Distance(p.transform.position, center) <= radius)
                    Destroy(p.gameObject);
            }
        }

        private void StartBowLeap()
        {
            if (bowLeapRoutine != null) StopCoroutine(bowLeapRoutine);
            bowLeapRoutine = StartCoroutine(BowLeapRoutine());
        }

        private IEnumerator BowLeapRoutine()
        {
            IsDirectionalSkillActive = true;
            currentWeapon = WeaponType.Bow;
            float dir = facingRight ? -1f : 1f;
            Vector2 start = transform.position;
            grounded = false;

            // 20 degrees above horizontal, 10 tiles of horizontal displacement.
            float g = Mathf.Max(0.01f, -Physics2D.gravity.y * gravityScale);
            float tan = Mathf.Tan(20f * Mathf.Deg2Rad);
            float vx = Mathf.Sqrt((10f * g) / (2f * tan));
            float vy = vx * tan;
            rb.gravityScale = gravityScale;
            rb.velocity = new Vector2(dir * vx, vy);
            invincibleTimer = Mathf.Max(invincibleTimer, 0.6f);

            int playerLayer = LayerMask.NameToLayer("Player");
            int platformLayer = LayerMask.NameToLayer("Platform");
            bool ignorePlatforms = playerLayer >= 0 && platformLayer >= 0;
            if (ignorePlatforms) Physics2D.IgnoreLayerCollision(playerLayer, platformLayer, true);

            // Fire at the original spot while the player is already moving away.
            yield return new WaitForSeconds(0.08f);
            FireArrowsAt(start + Vector2.up * 1.1f, 3, 12);

            float elapsed = 0f;
            while (elapsed < 3f)
            {
                elapsed += Time.deltaTime;
                if (elapsed > 0.15f && CheckGrounded() && rb.velocity.y <= 0.5f) break;
                yield return null;
            }

            grounded = true;
            rb.velocity = new Vector2(0f, Mathf.Min(rb.velocity.y, 0f));
            if (ignorePlatforms) Physics2D.IgnoreLayerCollision(playerLayer, platformLayer, false);
            IsDirectionalSkillActive = false;
            bowLeapRoutine = null;
            if (dustSprite != null)
                SpriteFade.Spawn(dustSprite, transform.position + Vector3.down * 0.15f, new Color(0.75f, 0.8f, 0.85f, 0.7f), 1.4f, 0.3f, 26);
        }

        private void FireArrowsAt(Vector2 target, int count, int damage)
        {
            if (arrowSprite == null) return;
            Vector2 origin = (Vector2)transform.position + Vector2.up * 1.1f;
            Vector2 baseDir = target - origin;
            if (baseDir.sqrMagnitude < 0.01f)
                baseDir = new Vector2(facingRight ? 1f : -1f, 0f);
            baseDir.Normalize();

            for (int i = 0; i < count; i++)
            {
                float offset = (i - (count - 1) * 0.5f) * 9f;
                Vector2 dir = Quaternion.Euler(0f, 0f, offset) * baseDir;
                Projectile.Spawn(arrowSprite, origin, dir, 15f, damage, ProjectileTeam.Player, Color.white);
            }
        }

        private void FireArrows(int count, int damage)
        {
            if (arrowSprite == null) return;
            Vector2 baseDir = new Vector2(facingRight ? 1f : -1f, 0f);
            Vector3 origin = (Vector2)transform.position + Vector2.up * 1.1f + baseDir * 0.55f;
            for (int i = 0; i < count; i++)
            {
                float offset = (i - (count - 1) * 0.5f) * 9f;
                Vector2 dir = Quaternion.Euler(0f, 0f, offset) * baseDir;
                Projectile.Spawn(arrowSprite, origin, dir, 15f, damage, ProjectileTeam.Player, Color.white);
            }
        }

        private void SpawnChainLine(Vector2 from, Vector2 to)
        {
            GameObject go = new GameObject("ChainFX");
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 10;
            line.widthMultiplier = 0.055f;
            line.sortingOrder = 29;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = new Color(0.95f, 0.8f, 0.45f, 0.95f);
            line.endColor = new Color(0.95f, 0.8f, 0.45f, 0.95f);
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * 0.22f;
                line.SetPosition(i, p);
            }
            Object.Destroy(go, 0.16f);
        }

        private EnemyWarden FindNearestEnemy(float maxDistance = 20f)
        {
            EnemyWarden[] all = FindObjectsOfType<EnemyWarden>();
            EnemyWarden best = null;
            float bestDist = maxDistance;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].IsDead) continue;
                float d = Vector2.Distance(transform.position, all[i].transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = all[i];
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ katana D transition
        private void StartKatanaBlinkDash()
        {
            currentWeapon = WeaponType.Katana;
            StartCoroutine(KatanaBlinkDashRoutine());
        }

        private IEnumerator KatanaBlinkDashRoutine()
        {
            float dir = facingRight ? 1f : -1f;
            const float maxDistance = 10f; // 10 tiles
            Vector2 start = transform.position;
            float distance = FindKatanaDashDistance(dir, maxDistance);
            Vector2 destination = start + new Vector2(dir * distance, 0f);

            katanaLockTimer = 2f; // held through the 0.7s vanish + 0.7s pose
            invincibleTimer = Mathf.Max(invincibleTimer, 1.5f);
            rb.velocity = Vector2.zero;

            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (shadow != null) shadow.gameObject.SetActive(false);

            // No slash yet: stay vanished for 0.7 seconds.
            yield return new WaitForSeconds(0.7f);

            transform.position = new Vector3(destination.x, destination.y, transform.position.z);
            rb.velocity = Vector2.zero;

            // The slash and path damage happen while the player is still invisible.
            DamageEnemiesAlongKatanaPath(start, destination);
            SpawnKatanaSlash(start, destination);

            // Let the fast slash finish completely (6 frames @ 30fps = 0.2s).
            yield return new WaitForSeconds(0.22f);

            if (spriteRenderer != null) spriteRenderer.enabled = true;
            if (shadow != null) shadow.gameObject.SetActive(true);

            ShowKatanaPose();
            yield return new WaitForSeconds(0.7f);

            katanaPosing = false;
            katanaLockTimer = 0f;
            if (animator != null)
            {
                animator.enabled = true;
                if (spriteRenderer != null) animator.Play("idle", true);
            }
        }

        private float FindKatanaDashDistance(float dir, float maxDistance)
        {
            Vector2 start = transform.position;
            const float step = 0.08f;
            float safe = 0f;

            for (float d = step; d <= maxDistance; d += step)
            {
                Vector2 p = start + new Vector2(dir * d, 0f);

                // Do not blink over a pit or off a platform.
                RaycastHit2D ground = Physics2D.Raycast(p + Vector2.up * 0.2f, Vector2.down, 1.4f, groundMask);
                if (ground.collider == null) break;

                // Do not reappear inside a wall or platform side.
                Vector2 center = p + Vector2.up * 0.85f;
                if (Physics2D.OverlapBox(center, new Vector2(0.6f, 1.6f), 0f, groundMask) != null)
                    break;

                safe = d;
            }

            return safe;
        }

        private void DamageEnemiesAlongKatanaPath(Vector2 start, Vector2 end)
        {
            float minX = Mathf.Min(start.x, end.x) - 0.45f;
            float maxX = Mathf.Max(start.x, end.x) + 0.45f;
            EnemyWarden[] all = FindObjectsOfType<EnemyWarden>();
            bool landed = false;
            Vector3 sparkPos = (Vector2)transform.position + Vector2.up * 1.1f;

            for (int i = 0; i < all.Length; i++)
            {
                EnemyWarden w = all[i];
                if (w == null || w.IsDead) continue;
                Vector2 p = w.transform.position;
                if (p.x < minX || p.x > maxX) continue;
                if (Mathf.Abs(p.y - start.y) > 1.7f) continue;

                // Same feedback as a normal hit, plus the heavy D-dash launch.
                w.TakeDashSlashHit(50, transform.position);
                landed = true;
                sparkPos = (Vector2)w.transform.position + Vector2.up * 1.1f;
            }

            // Same extra hit feedback as PerformAttackHit: player spark + hitstop + shake.
            if (landed)
            {
                if (sparkSprite != null)
                    SpriteFade.Spawn(sparkSprite, sparkPos, new Color(1f, 0.9f, 0.6f, 1f), 1.7f, 0.22f, 27);
                if (GameManager.I != null)
                {
                    GameManager.I.HitStop(0.05f);
                    GameManager.I.Shake(0.5f, 0.3f);
                }
            }
        }

        private void SpawnKatanaSlash(Vector2 from, Vector2 to)
        {
            if (katanaSlashFrames == null || katanaSlashFrames.Length == 0) return;
            float length = Mathf.Abs(to.x - from.x);
            if (length < 0.2f) return;
            Vector3 center = new Vector3((from.x + to.x) * 0.5f, Mathf.Max(from.y, to.y) + 1.05f, 0f);
            KatanaSlashFx.Spawn(katanaSlashFrames, center, length, facingRight);
        }

        private void ShowKatanaPose()
        {
            // Use one frame from the baked katana run sequence as the D post-dash pose.
            katanaPosing = true;
            if (animator != null) animator.enabled = false;
            if (shieldRenderer != null) shieldRenderer.enabled = false;
            if (heldWeaponRenderer != null) heldWeaponRenderer.enabled = false;
            if (spriteRenderer != null && katanaPoseSprite != null)
                spriteRenderer.sprite = katanaPoseSprite;
        }

        private bool CheckGrounded()
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.03f;
            RaycastHit2D hit = Physics2D.BoxCast(origin, new Vector2(0.62f, 0.1f), 0f, Vector2.down, 0.12f, groundMask);
            if (hit.collider != null) return true;
            // Small grace while walking down slopes / tile seams.
            return groundedGrace > 0f && Mathf.Abs(rb.velocity.y) < 0.6f && Physics2D.OverlapBox(origin + Vector2.down * 0.08f, new Vector2(0.6f, 0.12f), 0f, groundMask) != null;
        }

        private void UpdateGuard()
        {
            CombatStanceManager manager = CombatStanceManager.Instance;
            bool defenseStance = manager != null && manager.Stance == CombatStance.Defense;

            guardWindow = Mathf.Max(0f, guardWindow - Time.deltaTime);
            perfectTimer = Mathf.Max(0f, perfectTimer - Time.deltaTime);
            guardBrokenTimer = Mathf.Max(0f, guardBrokenTimer - Time.deltaTime);

            if (!defenseStance)
            {
                guarding = false;
                guardWindow = 0f;
                perfectQueued = false;
                perfectTimer = 0f;
            }
            else
            {
                if (Input.GetMouseButtonDown(1) && guardBrokenTimer <= 0f && !dead)
                {
                    guardWindow = normalGuardWindow;
                    if (manager.IsPerfectWindowOpen())
                    {
                        perfectQueued = true;
                        perfectTimer = 0.2f;
                    }
                }
                bool holding = Input.GetMouseButton(1);
                guarding = holding && manager.Rage > 0 && guardBrokenTimer <= 0f && !dead;
            }

            if (perfectTimer <= 0f) perfectQueued = false;
            UpdateEquipment(defenseStance);
        }

        private void UpdateEquipment(bool defenseStance)
        {
            bool special = dead || katanaPosing || katanaLockTimer > 0f ||
                           (GameManager.I != null && GameManager.I.IsRespawning);
            CombatStanceManager stanceManager = CombatStanceManager.Instance;
            bool attackStance = stanceManager != null && stanceManager.Stance == CombatStance.Attack;
            bool neutralStance = stanceManager != null && stanceManager.Stance == CombatStance.Neutral;
            bool hammerSpin = IsDirectionalSkillActive && currentWeapon == WeaponType.Hammer;
            bool chainHook = IsDirectionalSkillActive && currentWeapon == WeaponType.Chain;
            if (stanceManager != null && stanceManager.IsTransitioning)
                special = true;

            // Shield: hidden in Neutral and Attack; front hand only in Defense.
            if (shieldRenderer != null)
            {
                shieldRenderer.enabled = !special && !attackStance && !neutralStance && !hammerSpin && !chainHook;
                if (!special && !attackStance && !neutralStance && !hammerSpin && !chainHook)
                {
                    // Defense: shield is in the front hand. Otherwise it rests in the rear hand.
                    float side = defenseStance
                        ? (facingRight ? 0.44f : -0.44f)
                        : (facingRight ? -0.38f : 0.38f);
                    shieldRenderer.transform.localPosition = new Vector3(side, 1.0f, 0f);
                    shieldRenderer.sortingOrder = defenseStance ? 22 : 18;
                    shieldRenderer.flipX = !facingRight;
                    shieldRenderer.color = perfectQueued ? new Color(0.8f, 0.95f, 1f, 1f) : Color.white;
                }
            }

            // Katana visuals are fully baked into the new sequences. Never show a
            // separate katana object for the player.
            bool hideKatana = currentWeapon == WeaponType.Katana;
            bool hideChain = currentWeapon == WeaponType.Chain;
            bool hideHammerAttack = attacking && currentWeapon == WeaponType.Hammer;
            if (heldWeaponRenderer != null)
            {
                heldWeaponRenderer.enabled = !special && !neutralStance && !hideKatana && !hideChain && !hammerSpin && !hideHammerAttack && !chainHook;
                if (!special && !neutralStance && !hideKatana && !hideChain && !hammerSpin && !hideHammerAttack && !chainHook)
                {
                    heldWeaponRenderer.flipX = !facingRight;
                    heldWeaponRenderer.color = Color.white;

                    if (defenseStance)
                    {
                        heldWeaponRenderer.sprite = HeldWeaponSprite();
                        heldWeaponRenderer.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                        heldWeaponRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, facingRight ? 30f : -30f);
                        heldWeaponRenderer.flipX = facingRight;
                        heldWeaponRenderer.sortingOrder = 19;
                    }
                    else
                    {
                        heldWeaponRenderer.sprite = HeldWeaponSprite();
                        heldWeaponRenderer.sortingOrder = 21;

                        Vector3 pos;
                        switch (currentWeapon)
                        {
                            case WeaponType.Chain:
                                pos = new Vector3(facingRight ? 1.02f : -1.02f, 0.95f, 0f);
                                break;
                            case WeaponType.Hammer:
                            case WeaponType.Bow:
                                pos = new Vector3(facingRight ? 0.58f : -0.58f, 1.02f, 0f);
                                break;
                            default:
                                pos = new Vector3(facingRight ? 1.18f : -1.18f, 1.22f, 0f);
                                break;
                        }
                        heldWeaponRenderer.transform.localPosition = pos;
                        heldWeaponRenderer.transform.localRotation = Quaternion.identity;
                    }
                }
            }
        }

        private Sprite HeldWeaponSprite()
        {
            switch (currentWeapon)
            {
                case WeaponType.Chain: return null;
                case WeaponType.Hammer: return heldHammerSprite;
                case WeaponType.Bow: return heldBowSprite;
                default: return null;
            }
        }

        private void SetGuard(bool value)
        {
            guarding = value;
            guardWindow = 0f;
            perfectQueued = false;
            perfectTimer = 0f;
            if (shieldRenderer != null) shieldRenderer.enabled = value;
            if (!value && heldWeaponRenderer != null) heldWeaponRenderer.enabled = false;
        }

        public void BreakGuard()
        {
            guarding = false;
            guardWindow = 0f;
            perfectQueued = false;
            perfectTimer = 0f;
            guardBrokenTimer = 0.4f;
            if (shieldRenderer != null) shieldRenderer.enabled = false;
        }

        private bool FacingSource(Vector2 source)
        {
            float dx = source.x - transform.position.x;
            if (Mathf.Abs(dx) < 0.65f) return true;
            return Mathf.Sign(dx) == (facingRight ? 1f : -1f);
        }

        /// <summary>
        /// Called by enemy melee attacks and enemy projectiles. A tap (0.2s window),
        /// a held shield, or a queued perfect tap can block; returns true if blocked.
        /// </summary>
        public bool TryBlock(Vector2 source, bool ranged, EnemyWarden attacker = null)
        {
            if (dead) return false;
            CombatStanceManager manager = CombatStanceManager.Instance;
            if (manager == null || manager.Stance != CombatStance.Defense) return false;
            if (!FacingSource(source)) return false;

            bool perfect = perfectQueued && perfectTimer > 0f;
            bool hasGuard = guarding || guardWindow > 0f || perfect;
            if (!hasGuard) return false;

            perfectQueued = false;
            perfectTimer = 0f;
            guardWindow = 0f;
            invincibleTimer = Mathf.Max(invincibleTimer, 0.22f);
            flashTimer = 0f;

            manager.OnBlockSuccess(perfect, ranged);

            // Normal block: the player is nudged back; perfect block: the attacker is repelled.
            if (perfect)
            {
                if (attacker != null)
                {
                    float dir = Mathf.Sign(attacker.transform.position.x - transform.position.x);
                    if (Mathf.Approximately(dir, 0f)) dir = facingRight ? 1f : -1f;
                    attacker.ApplyBlockRecoil(dir);
                }
            }
            else
            {
                float dir = Mathf.Sign(transform.position.x - source.x);
                if (Mathf.Approximately(dir, 0f)) dir = facingRight ? -1f : 1f;
                rb.velocity = new Vector2(dir * 4.2f, rb.velocity.y);
            }

            Vector3 p = shieldRenderer != null ? shieldRenderer.transform.position : (Vector3)transform.position + Vector3.up * 1f;
            Color color = perfect ? new Color(1f, 0.88f, 0.45f, 1f) : new Color(0.42f, 0.78f, 1f, 0.95f);
            if (blockGlowSprite != null)
                SpriteFade.Spawn(blockGlowSprite, p, color, perfect ? 1.55f : 1.1f, perfect ? 0.36f : 0.28f, 30);
            if (sparkSprite != null)
                SpriteFade.Spawn(sparkSprite, p + new Vector3(0.1f, 0f, 0f), color, perfect ? 2.1f : 1.5f, 0.2f, 31);

            if (GameManager.I != null && !manager.IsTransitioning)
            {
                GameManager.I.HitStop(perfect ? 0.05f : 0.03f);
                GameManager.I.Shake(perfect ? 0.22f : 0.12f, 0.12f);
            }
            return true;
        }

        /// <summary>Called by the stance manager after a 100-rage direction choice.</summary>
        public void ExecuteDirectionalSkill(int dir)
        {
            switch (dir)
            {
                case 0: // up: jump, chain-hook an enemy 5-20 tiles away, pull self to it
                    currentWeapon = WeaponType.Chain;
                    StartChainHook();
                    break;
                case 1: // left: backward bow leap + triple shot at the original spot
                    currentWeapon = WeaponType.Bow;
                    StartBowLeap();
                    break;
                case 2: // down: hammer two-turn spin, AoE damage and projectile clear
                    currentWeapon = WeaponType.Hammer;
                    StartHammerSpin();
                    break;
                case 3: // right: katana blink dash (special D transition skill)
                    currentWeapon = WeaponType.Katana;
                    StartKatanaBlinkDash();
                    break;
            }
            // Do not force the legacy generic attack clip here. Directional skills
            // either play their own sequence (D pose/bow leap) or let UpdateVisuals
            // select the correct clip.
        }

        private void UpdateVisuals()
        {
            if (katanaPosing)
            {
                if (spriteRenderer != null)
                {
                    if (katanaPoseSprite != null) spriteRenderer.sprite = katanaPoseSprite;
                    spriteRenderer.flipX = !facingRight;
                    spriteRenderer.color = Color.white;
                }
                return;
            }
            if (spriteRenderer != null) spriteRenderer.flipX = !facingRight;
            if (animator == null) return;

            if (hurtTimer > 0f)
            {
                animator.Play("hurt");
                return;
            }
            if (attacking)
            {
                if (currentWeapon == WeaponType.Katana && animator.HasClip("katana_attack"))
                    animator.Play("katana_attack");
                else if (currentWeapon == WeaponType.Hammer && animator.HasClip("hammer_attack"))
                    animator.Play("hammer_attack");
                else if (currentWeapon == WeaponType.Chain && animator.HasClip("chain_attack"))
                    animator.Play("chain_attack");
                else
                    animator.Play("attack");
                return;
            }
            if (IsDirectionalSkillActive && currentWeapon == WeaponType.Hammer && animator.HasClip("hammer_spin"))
            {
                animator.Play("hammer_spin");
                return;
            }
            if (IsDirectionalSkillActive && currentWeapon == WeaponType.Chain && animator.HasClip("chain_special"))
            {
                animator.Play("chain_special");
                return;
            }
            CombatStanceManager stance = CombatStanceManager.Instance;
            if (stance != null && stance.Stance == CombatStance.Attack && currentWeapon == WeaponType.Katana)
            {
                if (grounded && Mathf.Abs(rb.velocity.x) > 0.25f) animator.Play("katana_run");
                else animator.Play("katana_idle");
                return;
            }
            if (stance != null && stance.Stance == CombatStance.Attack && currentWeapon == WeaponType.Chain)
            {
                if (grounded && Mathf.Abs(rb.velocity.x) > 0.25f && animator.HasClip("chain_run"))
                    animator.Play("chain_run");
                else if (animator.HasClip("chain_idle"))
                    animator.Play("chain_idle");
                else
                    animator.Play(grounded && Mathf.Abs(rb.velocity.x) > 0.25f ? "run" : "idle");
                return;
            }

            if (!grounded)
            {
                animator.Play(rb.velocity.y > 0.4f ? "jump" : "fall");
                return;
            }
            if (Mathf.Abs(rb.velocity.x) > 0.25f) animator.Play("run");
            else animator.Play("idle");
        }

        public bool CanSwitchWeapon()
        {
            if (dead || IsDirectionalSkillActive || katanaLockTimer > 0f || attacking) return false;
            EnemyWarden[] all = FindObjectsOfType<EnemyWarden>();
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].IsAggroed) return false;
            return true;
        }

        public void SetWeapon(WeaponType weapon)
        {
            if (dead) return;
            currentWeapon = weapon;
            attacking = false;
            attackTimer = 0f;
            attackHitDone = false;
            attackSecondHitDone = false;
            cooldownTimer = Mathf.Max(cooldownTimer, 0.15f);
        }

        public void TakeDamage(int amount, Vector2 source, float knockback = 7.5f)
        {
            if (dead || invincibleTimer > 0f || (GameManager.I != null && GameManager.I.IsRespawning)) return;
            health = Mathf.Max(0, health - amount);
            invincibleTimer = invincibleTime;
            flashTimer = 0.1f;
            hurtTimer = 0.26f;
            knockbackTimer = 0.45f;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            attacking = false;
            attackTimer = 0f;
            jumpCutApplied = true;
            float dir = Mathf.Sign(transform.position.x - source.x);
            if (Mathf.Approximately(dir, 0f)) dir = -1f;
            rb.velocity = new Vector2(dir * Mathf.Max(knockback, 8.5f), 7.2f);
            if (animator != null) animator.Play("hurt", true);
            if (GameManager.I != null)
            {
                GameManager.I.Shake(0.28f, 0.2f);
                GameManager.I.HitStop(0.06f);
            }
            if (health <= 0) Die();
        }

        public void HealFull()
        {
            health = maxHealth;
        }

        private void Die()
        {
            if (dead) return;
            dead = true;
            knockbackTimer = 0f;
            katanaLockTimer = 0f;
            katanaPoseFrames = 0;
            katanaPosing = false;
            attacking = false;
            SetGuard(false);
            rb.velocity = Vector2.zero;
            rb.simulated = false;
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            if (animator != null) animator.Play("hurt", true);
            if (GameManager.I != null) GameManager.I.PlayerDied();
        }

        public void Respawn(Vector2 position)
        {
            dead = false;
            health = maxHealth;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            rb.simulated = true;
            rb.velocity = Vector2.zero;
            invincibleTimer = respawnInvincibleTime;
            hurtTimer = 0f;
            flashTimer = 0f;
            knockbackTimer = 0f;
            attacking = false;
            attackTimer = 0f;
            cooldownTimer = 0f;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            facingRight = true;
            guarding = false;
            guardWindow = 0f;
            perfectQueued = false;
            perfectTimer = 0f;
            guardBrokenTimer = 0f;
            katanaLockTimer = 0f;
            katanaPoseFrames = 0;
            katanaPosing = false;
            currentWeapon = WeaponType.Katana;
            if (shieldRenderer != null) shieldRenderer.enabled = false;
            if (heldWeaponRenderer != null) heldWeaponRenderer.enabled = false;
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            if (animator != null) animator.Play("idle", true);
            if (GameManager.I != null && GameManager.I.CameraFollow != null)
                GameManager.I.CameraFollow.SnapToTarget();
        }

        private void SpawnDust(int count)
        {
            if (dustSprite == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 0.05f, 0f);
                SpriteFade.Spawn(dustSprite, p, new Color(0.72f, 0.78f, 0.9f, 0.5f), 0.7f, 0.28f, 17);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube((Vector2)transform.position + Vector2.up * 0.03f + Vector2.down * 0.06f, new Vector3(0.62f, 0.1f, 0f));
            Gizmos.color = Color.red;
            Vector3 c = (Vector2)transform.position + new Vector2((facingRight ? 1f : -1f) * attackBoxOffsetX, attackBoxOffsetY);
            Gizmos.DrawWireCube(c, new Vector3(attackBoxSize.x, attackBoxSize.y, 0f));
        }
    }
}
