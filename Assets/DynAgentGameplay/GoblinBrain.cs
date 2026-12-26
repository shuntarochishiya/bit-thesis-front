using System.Collections;
using UnityEngine;

namespace DynAgentGameplay
{
    [DisallowMultipleComponent]
    public sealed class GoblinBrain : MonoBehaviour
    {
        [Header("Patrol")]
        [Min(0.5f)] public float patrolRadius = 5f;
        [Min(0f)] public float walkSpeed = 1.1f;
        [Header("Chase and attack")]
        [Min(0.5f)] public float sightRange = 9f;
        [Min(0f)] public float chaseSpeed = 2.5f;
        [Min(0.5f)] public float attackRange = 1.8f;
        [Min(0.3f)] public float attackCooldown = 1.8f;
        private Vector3 origin, destination;
        private Transform player;
        private Animator animator;
        private RuntimeAnimatorController original;
        private string current;
        private float waitUntil, nextAttack;
        private bool movingToDestination, attacking, dead;
        private RpgWorldTarget target;
        private CharacterController motor;
        private CapsuleCollider[] originalCapsules;
        private bool[] capsuleWasEnabled;
        private bool ownsMotor;
        private int lastMoveFrame = -1;
        private float verticalSpeed;
        private const float Gravity = -20f;

        private void Start()
        {
            origin = transform.position;
            target = GetComponent<RpgWorldTarget>();
            var pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.transform;
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            var controller = Resources.Load<RuntimeAnimatorController>("GoblinRealtime");
            if (animator == null || controller == null)
            {
                Debug.LogWarning("Goblin combat: animation controller not ready. Check Console for missing goblin assets.", this);
                enabled = false;
                return;
            }
            original = animator.runtimeAnimatorController;
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            SetAnim("Idle", 1f);
            waitUntil = Time.time + Random.Range(1f, 3f);
            SetupMotor();
        }
        private void Update()
        {
            var combat = RealtimeCombat.Instance;
            if (player == null || combat == null || !combat.Ready) { SetAnim("Idle", 1f); return; }
            if (!combat.EnemyAlive)
            {
                if (!dead) { dead = true; attacking = false; if (target != null) target.enabled = false; SetAnim("Death", 1f); }
                return;
            }
            if (dead)
            {
                dead = false;
                if (target != null) target.enabled = true;
                current = null;
                waitUntil = Time.time + 1f;
            }
            if (!combat.PlayerAlive || combat.UiLocked) { SetAnim("Idle", 1f); return; }
            if (attacking) return;
            Vector3 delta = player.position - transform.position;
            delta.y = 0;
            float distance = delta.magnitude;
            bool seen = distance <= sightRange && ClearLine(transform, player);
            if (seen)
            {
                movingToDestination = false;
                if (distance > attackRange)
                {
                    bool moved = Move(delta.normalized, chaseSpeed);
                    SetAnim(moved ? "Walk" : "Idle", moved ? 1.8f : 1f);
                }
                else
                {
                    Face(delta);
                    SetAnim("Idle", 1f);
                    if (Time.time >= nextAttack) StartCoroutine(Attack());
                }
                return;
            }
            if (Time.time < waitUntil) { SetAnim("Idle", 1f); return; }
            if (!movingToDestination)
            {
                Vector2 offset = Random.insideUnitCircle * patrolRadius;
                destination = origin + new Vector3(offset.x, 0, offset.y);
                movingToDestination = true;
            }
            Vector3 travel = destination - transform.position;
            travel.y = 0;
            if (travel.magnitude < 0.35f || !Move(travel.normalized, walkSpeed))
            {
                movingToDestination = false;
                waitUntil = Time.time + Random.Range(1.5f, 4f);
                SetAnim("Idle", 1f);
            }
            else SetAnim("Walk", 1f);
        }
        private IEnumerator Attack()
        {
            attacking = true;
            nextAttack = Time.time + attackCooldown;
            SetAnim("Attack", 1f, true);
            yield return new WaitForSeconds(0.4f);
            var combat = RealtimeCombat.Instance;
            if (combat != null && !combat.UiLocked && combat.PlayerAlive && combat.EnemyAlive && player != null)
            {
                Vector3 delta = player.position - transform.position;
                delta.y = 0;
                if (delta.magnitude <= attackRange + 0.25f && ClearLine(transform, player)) combat.GoblinStrike();
            }
            // Wait for the actual imported attack clip, without looping it.
            float started = Time.time;
            while (animator != null && Time.time - started < 4f)
            {
                if (!animator.IsInTransition(0))
                {
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.IsName("Attack") && state.normalizedTime >= 0.98f) break;
                }
                yield return null;
            }
            attacking = false;
            if (!dead) SetAnim("Idle", 1f);
        }
        private void SetupMotor()
        {
            originalCapsules = GetComponents<CapsuleCollider>();
            capsuleWasEnabled = new bool[originalCapsules.Length];
            CapsuleCollider source = null;
            for (int i = 0; i < originalCapsules.Length; i++)
            {
                var capsule = originalCapsules[i];
                capsuleWasEnabled[i] = capsule.enabled;
                if (!capsule.enabled || capsule.isTrigger ||
                    (target != null && target.interactionZone == capsule)) continue;
                if (source == null && capsule.direction == 1) source = capsule;
            }
            motor = GetComponent<CharacterController>();
            if (motor == null)
            {
                motor = gameObject.AddComponent<CharacterController>();
                ownsMotor = true;
                // Work in local units: Unity scales the controller with the goblin.
                motor.radius = source != null ? Mathf.Max(0.05f, source.radius) : 0.75f;
                motor.height = source != null ? Mathf.Max(source.height, motor.radius * 2f) : 4.5f;
                // The provided prefab's pivot is at its feet; its old capsule extended below ground.
                motor.center = new Vector3(source != null ? source.center.x : 0f,
                    motor.height * 0.5f, source != null ? source.center.z : 0f);
                motor.slopeLimit = 50f;
                motor.stepOffset = Mathf.Min(0.75f, motor.height * 0.25f);
                motor.skinWidth = Mathf.Min(0.08f, motor.radius * 0.1f);
                motor.minMoveDistance = 0f;
            }
            for (int i = 0; i < originalCapsules.Length; i++)
            {
                var capsule = originalCapsules[i];
                if (!capsule.isTrigger && (target == null || target.interactionZone != capsule))
                    capsule.enabled = false;
            }
        }

        private bool Move(Vector3 direction, float speed)
        {
            if (motor == null || !motor.enabled || direction.sqrMagnitude < 0.001f) return false;
            Face(direction);
            Vector3 before = transform.position;
            float step = speed * Time.deltaTime;
            StepMotor(direction * step);
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            // Animate walking only when the controller actually moved.
            return moved.sqrMagnitude > step * step * 0.0025f;
        }

        private void LateUpdate()
        {
            // Apply gravity even while waiting, attacking, or standing at the edge of a slope.
            if (motor != null && motor.enabled && lastMoveFrame != Time.frameCount)
                StepMotor(Vector3.zero);
        }

        private void StepMotor(Vector3 horizontal)
        {
            if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += Gravity * Time.deltaTime;
            motor.Move(horizontal + Vector3.up * (verticalSpeed * Time.deltaTime));
            if ((motor.collisionFlags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;
            lastMoveFrame = Time.frameCount;
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < 0.001f) return;
            // This goblin model faces local -Z instead of Unity's usual +Z.
            Quaternion facing = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 180f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, facing, Time.deltaTime * 8f);
        }
        public static bool ClearLine(Transform from, Transform to)
        {
            Vector3 start = from.position + Vector3.up * 0.9f;
            Vector3 end = to.position + Vector3.up * 0.9f;
            Vector3 direction = end - start;
            if (direction.sqrMagnitude < 0.0001f) return true;
            foreach (var hit in Physics.RaycastAll(start, direction.normalized, direction.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider != null && !hit.collider.transform.IsChildOf(from) && !hit.collider.transform.IsChildOf(to)) return false;
            return true;
        }
        private void SetAnim(string name, float speed, bool restart = false)
        {
            if (animator == null) return;
            animator.speed = speed;
            if (name == current && !restart) return;
            current = name;
            animator.CrossFadeInFixedTime(name, 0.12f, 0, 0f);
        }
        private void OnDestroy()
        {
            if (animator != null && original != null) animator.runtimeAnimatorController = original;
            if (originalCapsules != null && capsuleWasEnabled != null)
                for (int i = 0; i < originalCapsules.Length; i++)
                    if (originalCapsules[i] != null) originalCapsules[i].enabled = capsuleWasEnabled[i];
            if (ownsMotor && motor != null) Destroy(motor);
        }
    }
}
