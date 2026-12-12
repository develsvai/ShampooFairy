using UnityEngine;

namespace ShampooFairy.Mvp
{
    [CreateAssetMenu(menuName = "Shampoo Fairy/MVP Settings")]
    public sealed class MvpSettings : ScriptableObject
    {
        [Header("Prototype assumptions; not final game balance")]
        [Min(1f)] public float roundDuration = 180f;
        [Range(.01f,1f)] public float targetRatio = .35f;
        [Range(.05f,1f)] public float mouseSensitivity = .325f;
        public float fairySpeed = 8f;
        public float virusSpeed = 14f;
        [Min(.1f)] public float jumpHeight = .95f;
        public float portalChannelSeconds = 10f;
        [Min(.1f)] public float portalPauseSeconds = 20f;
        public float respawnSeconds = 30f;
        [Min(.1f)] public float infectionInterval = 1f;
        public float bugSpeed = 4.8f;
        [Min(.5f)] public float spawnInterval = 4f;
        public int maxBugs = 70;
        [Min(.1f)] public float pumpDuration = .85f;
        [Min(.01f)] public float pumpEnergyPerSecond = 5f;
        [Min(.54f)] public float splashRadius = .60f;
        [Range(0f, 40f)] public float sprayHalfAngle = 36f;
        public float cleanRange = 5f;
        public float attackRange = 6f;
        [Min(.1f)] public float virusAttackCooldown = 5f;
        [Min(.1f)] public float cleanseBlockSeconds = 20f;
        public float sealSeconds = 3f;
        public float skillCost = 20f;
        public float skillCooldown = 5f;
        public float skillRange = 7f;
        public float statusDuration = 4f;
        public float portalReach = 3f;
        public float portalSpacing = 5f;
        public float cleanseCost = .5f;
        public float botReaction = .85f;
        public float pickupRespawn = 18f;
        public int virusHitsToSuppress = 3;

        [Header("FairyModels")]
        public GameObject phantom, fuzzy;
        public GameObject shampoo, poisonVial;
        public GameObject portalActive, portalInactive;

        public bool HasModels => phantom && fuzzy && shampoo && poisonVial && portalActive && portalInactive;
    }
}
