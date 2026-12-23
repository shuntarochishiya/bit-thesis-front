using System;
using System.Collections.Generic;
using UnityEngine;

namespace DynAgentGameplay
{
    [DisallowMultipleComponent]
    public sealed class RpgWorldTarget : MonoBehaviour
    {
        // Keep Enemy=0 and Merchant=1 for existing serialized scene objects.
        public enum TargetKind { Enemy = 0, Merchant = 1, Bartender = 2 }
        public TargetKind kind = TargetKind.Enemy;
        [Tooltip("Leave empty to use the name for the selected Kind.")]
        public string displayName = "";
        [Min(0.5f)] public float interactionDistance = 3f;
        [Tooltip("Optional point on the NPC. If empty, use this object's position.")]
        public Transform interactionPoint;
        [Tooltip("Optional existing trigger collider. When assigned, use its actual volume instead of Interaction Distance.")]
        public Collider interactionZone;

        [Header("Physical collision with the player")]
        [Tooltip("Automatically creates a non-trigger CapsuleCollider if this NPC has no non-trigger CapsuleCollider on its root object.")]
        public bool ensurePhysicalCollider = true;
        [Min(0.2f)] public float physicalColliderHeight = 1.8f;
        [Min(0.05f)] public float physicalColliderRadius = 0.35f;
        [Tooltip("Assumes the NPC root pivot is at its feet. Adjust Y if the model pivot is elsewhere.")]
        public Vector3 physicalColliderCenter = new Vector3(0f, 0.9f, 0f);

        internal static readonly HashSet<RpgWorldTarget> EnabledTargets = new HashSet<RpgWorldTarget>();

        public string BackendTarget
        {
            get
            {
                switch (kind)
                {
                    case TargetKind.Merchant: return "merchant";
                    case TargetKind.Bartender: return "bartender";
                    default: return "enemy";
                }
            }
        }

        public string DisplayName
        {
            get
            {
                string name = (displayName ?? "").Trim();
                if (kind != TargetKind.Enemy &&
                    (string.Equals(name, "Forest goblin", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(name, "Goblin", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(name, "гоблин", StringComparison.OrdinalIgnoreCase)))
                    name = "";
                if (name.Length > 0) return name;
                switch (kind)
                {
                    case TargetKind.Merchant: return "Merchant";
                    case TargetKind.Bartender: return "Bartender";
                    default: return "Forest goblin";
                }
            }
        }

        public Vector3 InteractionPosition => interactionPoint != null
            ? interactionPoint.position : transform.position;

        private void Awake()
        {
            EnsurePhysicalCollider();
        }

        [ContextMenu("Ensure physical collider")]
        private void EnsurePhysicalCollider()
        {
            if (!ensurePhysicalCollider)
                return;

            CapsuleCollider[] existing = GetComponents<CapsuleCollider>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && !existing[i].isTrigger)
                    return; // A solid capsule already blocks the player.
            }

            CapsuleCollider bodyCollider = gameObject.AddComponent<CapsuleCollider>();
            bodyCollider.isTrigger = false;
            bodyCollider.direction = 1; // Y axis
            bodyCollider.height = Mathf.Max(0.2f, physicalColliderHeight);
            bodyCollider.radius = Mathf.Clamp(
                physicalColliderRadius,
                0.05f,
                bodyCollider.height * 0.5f
            );
            bodyCollider.center = physicalColliderCenter;
        }

        internal bool IsInRange(Vector3 position)
        {
            if (!isActiveAndEnabled) return false;
            if (interactionZone != null)
            {
                if (!interactionZone.enabled || !interactionZone.gameObject.activeInHierarchy)
                    return false;
                return (interactionZone.ClosestPoint(position) - position).sqrMagnitude <= 0.000001f;
            }
            float radius = Mathf.Max(0.5f, interactionDistance);
            return (InteractionPosition - position).sqrMagnitude <= radius * radius;
        }

        private void OnEnable() { EnabledTargets.Add(this); }
        private void OnDisable() { EnabledTargets.Remove(this); }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = kind == TargetKind.Enemy ? Color.red : Color.green;
            if (interactionZone == null)
                Gizmos.DrawWireSphere(InteractionPosition, Mathf.Max(0.5f, interactionDistance));

            if (ensurePhysicalCollider)
            {
                Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
                Vector3 worldCenter = transform.TransformPoint(physicalColliderCenter);
                float scale = Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
                float radius = physicalColliderRadius * scale;
                float height = physicalColliderHeight * Mathf.Abs(transform.lossyScale.y);
                Gizmos.DrawWireSphere(worldCenter + Vector3.up * Mathf.Max(0f, height * 0.5f - radius), radius);
                Gizmos.DrawWireSphere(worldCenter - Vector3.up * Mathf.Max(0f, height * 0.5f - radius), radius);
            }
        }
    }
}
