using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// Per-weapon normal-attack interval (from attack start to the next attack being
    /// available). Edited by Tools > Ashfall > Weapon Timings and applied by the
    /// AshfallFactory when the scene is rebuilt.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashfall/Weapon Timings", fileName = "WeaponTiming")]
    public class WeaponTimingSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Settings/WeaponTiming.asset";

        [Header("Full interval in seconds (animation + cooldown)")]
        public float katanaAttackInterval = 0.46f;
        public float chainAttackInterval = 0.74f;
        public float hammerAttackInterval = 0.84f;
        public float bowAttackInterval = 1.725f;

        public void ResetToDefaults()
        {
            katanaAttackInterval = 0.46f;
            chainAttackInterval = 0.74f;
            hammerAttackInterval = 0.84f;
            bowAttackInterval = 1.725f;
        }
    }
}
