using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ashfall
{
    /// <summary>Glue for respawns, hit-stop, camera shake and global handles.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public PlayerController player;
        public EnemyWarden enemy;
        public EnemyWarden[] enemies;
        public CameraFollow cameraFollow;
        public HUDController hud;

        public bool IsRespawning { get; private set; }
        public CameraFollow CameraFollow => cameraFollow;
        public PlayerController Player => player;
        public EnemyWarden Enemy => enemy;

        private Coroutine hitStopRoutine;
        private Coroutine respawnRoutine;

        private void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(gameObject);
                return;
            }
            I = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            int p = LayerMask.NameToLayer("Player");
            int e = LayerMask.NameToLayer("Enemy");
            if (p >= 0 && e >= 0) Physics2D.IgnoreLayerCollision(p, e, true);
            int platformLayer = LayerMask.NameToLayer("Platform");
            if (e >= 0 && platformLayer >= 0) Physics2D.IgnoreLayerCollision(e, platformLayer, true);
        }

        private void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (enemies == null || enemies.Length == 0) enemies = FindObjectsOfType<EnemyWarden>();
            if (enemy == null && enemies.Length > 0) enemy = enemies[0];
            if (cameraFollow == null) cameraFollow = FindObjectOfType<CameraFollow>();
            if (hud == null) hud = FindObjectOfType<HUDController>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }
            if (player != null && !player.IsDead && player.transform.position.y < -7.5f)
            {
                player.TakeDamage(9999, (Vector2)player.transform.position + Vector2.up, 0f);
            }
        }

        public void PlayerDied()
        {
            if (IsRespawning || player == null) return;
            IsRespawning = true;
            if (cameraFollow != null) cameraFollow.Shake(0.45f, 0.5f);
            if (respawnRoutine != null) StopCoroutine(respawnRoutine);
            respawnRoutine = StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSecondsRealtime(1.65f);
            if (enemies == null || enemies.Length == 0) enemies = FindObjectsOfType<EnemyWarden>();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null) enemies[i].ResetEncounter();
            }
            if (player != null) player.Respawn(player.spawnPoint);
            if (cameraFollow != null) cameraFollow.SnapToTarget();
            IsRespawning = false;
            respawnRoutine = null;
        }

        public void HitStop(float duration)
        {
            if (duration <= 0f) return;
            CombatStanceManager stance = CombatStanceManager.Instance;
            if (stance != null && stance.IsTransitioning) return;
            if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
            hitStopRoutine = StartCoroutine(HitStopRoutine(duration));
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(duration);
            CombatStanceManager stance = CombatStanceManager.Instance;
            Time.timeScale = (stance != null && stance.IsTransitioning) ? 0.2f : 1f;
            hitStopRoutine = null;
        }

        public void Shake(float amount, float duration)
        {
            if (cameraFollow != null) cameraFollow.Shake(amount, duration);
        }

        private void OnDestroy()
        {
            if (I == this) I = null;
            Time.timeScale = 1f;
        }
    }
}
