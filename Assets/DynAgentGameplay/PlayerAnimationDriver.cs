using UnityEngine;

// Runs on the existing player; the original animator controller is restored on disable.
[DisallowMultipleComponent]
public sealed class PlayerAnimationDriver : MonoBehaviour
{
    private Animator animator;
    private PlayerController player;
    private CharacterController motor;
    private RuntimeAnimatorController original;
    private string state;
    private bool dead;
    private bool wasGrounded;
    private bool jumped;
    private string oneShot;
    private float oneShotStarted;
    private bool allowAttackWhileLocked;
    private int idleIndex;
    private float idleEntered;
    private static readonly string[] Idles = { "Idle", "Idle2", "Idle3", "Idle4" };

    private void Start()
    {
        player = GetComponent<PlayerController>();
        motor = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        var generated = Resources.Load<RuntimeAnimatorController>("PlayerAnimationGenerated");
        if (animator == null || generated == null || player == null || motor == null)
        {
            Debug.LogWarning("Player animations are not ready. Check the Unity Console for the animation setup message.", this);
            enabled = false;
            return;
        }
        original = animator.runtimeAnimatorController;
        animator.runtimeAnimatorController = generated;
        animator.applyRootMotion = false;
        wasGrounded = motor.isGrounded;
    }

    private void Update()
    {
        if (animator == null || motor == null || player == null || dead) return;
        bool grounded = motor.isGrounded;
        bool moving = player.canMove && new Vector3(motor.velocity.x, 0f, motor.velocity.z).sqrMagnitude > 0.04f;
        if (!grounded && wasGrounded) jumped = true;
        if (grounded && !wasGrounded && jumped && player.canMove && oneShot == null)
            PlayOnce("Landing");
        if (grounded) jumped = false;
        wasGrounded = grounded;

        // Opening dialogue/inventory cancels attack/landing, but a real hit remains visible.
        if (!player.canMove && oneShot != "Hit" && !(oneShot == "Attack" && allowAttackWhileLocked)) oneShot = null;
        if (player.canMove && oneShot == null && Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
            allowAttackWhileLocked = false;
            PlayOnce("Attack");
        }
        if (oneShot != null)
        {
            if (!OneShotFinished()) return;
            oneShot = null;
        }
        if (!player.canMove) { UpdateIdle(); return; }
        if (!grounded) SetState("Jump");
        else if (player.IsCrouching) SetState(moving ? "CrouchWalk" : "CrouchIdle");
        else if (moving) SetState(player.IsSprinting ? "Run" : "Walk");
        else UpdateIdle();
    }

    public void PlayAttack()
    {
        if (dead || animator == null || oneShot == "Hit") return;
        allowAttackWhileLocked = true;
        PlayOnce("Attack");
    }
    public void PlayHit() { if (!dead && animator != null) PlayOnce("Hit"); }
    public void PlayDeath() { if (!dead && animator != null) { dead = true; oneShot = null; SetState("Death", true); } }

    private void PlayOnce(string name)
    {
        if (animator == null) return;
        oneShot = name;
        oneShotStarted = Time.time;
        SetState(name, true);
    }
    private bool OneShotFinished()
    {
        if (animator.IsInTransition(0)) return false;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.IsName(oneShot)) return info.normalizedTime >= 0.98f;
        // Avoid trapping controls forever if the generated state is missing.
        return Time.time - oneShotStarted > 2f;
    }
    private void UpdateIdle()
    {
        bool alreadyIdle = false;
        for (int i = 0; i < Idles.Length; i++)
            if (state == Idles[i]) { alreadyIdle = true; break; }
        if (!alreadyIdle)
        {
            idleIndex = 0;
            idleEntered = Time.time;
            SetState(Idles[idleIndex]);
            return;
        }
        if (Time.time - idleEntered < 1f || animator.IsInTransition(0)) return;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(state) || info.normalizedTime < 1f) return;
        // Pick a different idle only once the current clip has finished.
        idleIndex = (idleIndex + Random.Range(1, Idles.Length)) % Idles.Length;
        idleEntered = Time.time;
        SetState(Idles[idleIndex], true);
    }
    private void SetState(string name, bool restart = false)
    {
        if (state == name && !restart) return;
        state = name;
        animator.CrossFadeInFixedTime(name, 0.1f, 0, 0f);
    }
    private void OnDisable()
    {
        if (animator != null && original != null) animator.runtimeAnimatorController = original;
    }
}
