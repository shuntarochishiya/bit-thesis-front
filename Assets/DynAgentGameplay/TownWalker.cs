using System.Collections.Generic;
using UnityEngine;

namespace DynAgentGameplay
{
    // Simple local movement along nearby street nodes; no dialogue or combat.
    [DisallowMultipleComponent]
    public sealed class TownWalker : MonoBehaviour
    {
        private IList<Vector3> roads;
        private Animator animator;
        private CharacterController motor;
        private Vector3 destination;
        private bool hasDestination;
        private float waitUntil, stuckSince, verticalSpeed;
        private float speed;
        private string currentState;

        public void Initialize(IList<Vector3> streetNodes, Animator characterAnimator)
        {
            roads = streetNodes;
            animator = characterAnimator;
            motor = GetComponent<CharacterController>();
            if (motor == null)
            {
                motor = gameObject.AddComponent<CharacterController>();
                motor.radius = 0.3f;
                motor.height = 1.8f;
                motor.center = new Vector3(0f, 0.9f, 0f);
                motor.slopeLimit = 45f;
                motor.stepOffset = 0.25f;
                motor.skinWidth = 0.04f;
                motor.minMoveDistance = 0f;
            }
            speed = Random.Range(0.8f, 1.2f);
            waitUntil = Time.time + Random.Range(0.3f, 3f);
            Animate("Idle");
        }
        private void Update()
        {
            if (motor == null || roads == null || animator == null) return;
            Vector3 motion = Vector3.zero;
            if (!hasDestination && Time.time >= waitUntil) ChooseDestination();
            if (hasDestination)
            {
                Vector3 to = destination - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < 0.35f)
                {
                    hasDestination = false;
                    waitUntil = Time.time + Random.Range(1.2f, 4f);
                    Animate("Idle");
                }
                else
                {
                    Vector3 direction = to / distance;
                    Vector3 ground;
                    // Do not walk off a ledge when a road has no supporting ground.
                    if (TownCrowd.FindGround(transform.position + direction * 0.45f, out ground) &&
                        Mathf.Abs(ground.y - transform.position.y) <= 0.55f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation,
                            Quaternion.LookRotation(direction), 6f * Time.deltaTime);
                        motion = direction * Mathf.Min(speed * Time.deltaTime, distance);
                    }
                    else
                    {
                        hasDestination = false;
                        waitUntil = Time.time + Random.Range(1f, 3f);
                    }
                }
            }
            if (motor.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += -20f * Time.deltaTime;
            Vector3 before = transform.position;
            motor.Move(motion + Vector3.up * (verticalSpeed * Time.deltaTime));
            if ((motor.collisionFlags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            if (motion.sqrMagnitude > 0f && moved.sqrMagnitude > motion.sqrMagnitude * 0.0025f)
            {
                stuckSince = 0f;
                Animate("Walk");
            }
            else
            {
                Animate("Idle");
                if (hasDestination && motion.sqrMagnitude > 0f)
                {
                    if (stuckSince <= 0f) stuckSince = Time.time;
                    if (Time.time - stuckSince >= 1.2f)
                    {
                        hasDestination = false;
                        waitUntil = Time.time + Random.Range(1f, 3f);
                        stuckSince = 0f;
                    }
                }
            }
        }
        private void ChooseDestination()
        {
            var candidates = new List<Vector3>();
            Vector3 here = transform.position;
            foreach (var node in roads)
            {
                float dx = Mathf.Abs(node.x - here.x);
                float dz = Mathf.Abs(node.z - here.z);
                float distance = new Vector2(dx, dz).magnitude;
                if (distance < 1.4f || distance > 5.2f || Mathf.Abs(node.y - here.y) > 0.7f) continue;
                // Prefer road segments along the grid instead of cutting diagonally through houses.
                if (Mathf.Min(dx, dz) > 1.5f) continue;
                candidates.Add(node);
            }
            if (candidates.Count == 0)
            {
                waitUntil = Time.time + Random.Range(2f, 4f);
                return;
            }
            destination = candidates[Random.Range(0, candidates.Count)];
            hasDestination = true;
            stuckSince = 0f;
        }
        private void Animate(string state)
        {
            if (animator == null || currentState == state) return;
            currentState = state;
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, 0.16f, 0, 0f);
        }
    }
}
