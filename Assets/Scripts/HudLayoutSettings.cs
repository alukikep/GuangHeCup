using UnityEngine;

namespace Ashfall
{
    /// <summary>
    /// User-editable HUD layout. Anchored positions use the 480x270 reference canvas.
    /// The Ashfall HUD Layout editor window edits this asset and the factory applies it
    /// whenever the scene is rebuilt.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashfall/HUD Layout", fileName = "HudLayout")]
    public class HudLayoutSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Settings/HudLayout.asset";

        [Header("Bottom-left anchored roots (x, y)")]
        public Vector2 attackButtonPosition = new Vector2(138f, 40f);
        public Vector2 weaponSwitchPosition = new Vector2(75f, 47f);

        [Header("Bottom-right anchored defense root (x negative)")]
        public Vector2 defenseButtonPosition = new Vector2(-138f, 40f);

        [Header("Weapon wheel centre (480x270 reference)")]
        public Vector2 weaponWheelPosition = new Vector2(160f, 62f);

        [Header("Links")]
        public bool linkAttackDefense = true;
        public bool wheelFollowsAttack = true;

        public Vector2 ResolvedDefense()
        {
            return linkAttackDefense
                ? new Vector2(-attackButtonPosition.x, defenseButtonPosition.y)
                : defenseButtonPosition;
        }

        public Vector2 ResolvedWheel()
        {
            return wheelFollowsAttack
                ? new Vector2(attackButtonPosition.x + 22f, attackButtonPosition.y + 22f)
                : weaponWheelPosition;
        }

        public void ResetToDefaults()
        {
            attackButtonPosition = new Vector2(138f, 40f);
            weaponSwitchPosition = new Vector2(75f, 47f);
            defenseButtonPosition = new Vector2(-138f, 40f);
            weaponWheelPosition = new Vector2(160f, 62f);
            linkAttackDefense = true;
            wheelFollowsAttack = true;
        }
    }
}
