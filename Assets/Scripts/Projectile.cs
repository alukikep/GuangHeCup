using UnityEngine;

namespace Ashfall
{
    public enum ProjectileTeam { Player, Enemy }

    /// <summary>Simple 2D projectile used by the Warden's orb and the player's bow.</summary>
    public class Projectile : MonoBehaviour
    {
        public ProjectileTeam team;
        public Vector2 direction;
        public float speed = 8f;
        public int damage = 10;
        public float lifetime = 3.5f;
        public float radius = 0.2f;
        public Color tint = Color.white;

        private SpriteRenderer sr;
        private float age;

        public static Projectile Spawn(Sprite sprite, Vector3 position, Vector2 dir, float speed, int damage, ProjectileTeam team, Color tint)
        {
            if (sprite == null) return null;
            GameObject go = new GameObject(team + "Projectile");
            go.transform.position = position;
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 25;
            renderer.color = tint;
            Projectile p = go.AddComponent<Projectile>();
            p.sr = renderer;
            p.direction = dir.normalized;
            p.speed = speed;
            p.damage = damage;
            p.team = team;
            p.tint = tint;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            return p;
        }

        private void Update()
        {
            float speedScale = team == ProjectileTeam.Enemy ? CombatStanceManager.ProjectileSpeedScale : 1f;
            transform.position += (Vector3)(direction * speed * speedScale * Time.deltaTime);
            age += Time.deltaTime;
            if (age >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            if (team == ProjectileTeam.Enemy)
            {
                Collider2D hit = Physics2D.OverlapCircle(transform.position, radius, LayerMask.GetMask("Player"));
                if (hit != null)
                {
                    PlayerController p = hit.GetComponentInParent<PlayerController>();
                    if (p != null)
                    {
                        if (!p.TryBlock(transform.position, true))
                            p.TakeDamage(damage, transform.position, 2.5f);
                    }
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                Collider2D hit = Physics2D.OverlapCircle(transform.position, radius, LayerMask.GetMask("Enemy"));
                if (hit != null)
                {
                    EnemyWarden e = hit.GetComponentInParent<EnemyWarden>();
                    if (e != null)
                    {
                        e.TakeDamage(damage, transform.position, false);
                        if (GameManager.I != null)
                        {
                            GameManager.I.HitStop(0.025f);
                            GameManager.I.Shake(0.08f, 0.1f);
                        }
                    }
                    Destroy(gameObject);
                    return;
                }
            }

            if (Physics2D.OverlapCircle(transform.position, 0.08f, LayerMask.GetMask("Ground")) != null)
                Destroy(gameObject);
        }
    }
}
