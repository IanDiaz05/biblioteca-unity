using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class SimpleFPSController : MonoBehaviour
{
    [Header("Movimiento")]
    public float moveSpeed = 5f;
    public float jumpHeight = 1.2f;
    public float gravity = -9.81f;

    [Header("Raton")]
    [Tooltip("Grados por pixel de raton (delta del nuevo Input System).")]
    public float mouseSensitivity = 0.15f;
    [Header("Gamepad")]
    [Tooltip("Grados por segundo del stick derecho.")]
    public float gamepadLookSpeed = 120f;
    public Camera playerCamera;
    public float eyeHeight = 1.6f;
    public float eyeForwardOffset = 0.2f;

    private CharacterController controller;
    private Animator animator;
    private float pitch = 0f;
    private float verticalVelocity = 0f;

    private bool HasParam(string paramName)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;
        foreach (var p in animator.parameters)
        {
            if (p.name == paramName)
                return true;
        }
        return false;
    }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null)
        {
            var camObj = GameObject.FindGameObjectWithTag("MainCamera");
            if (camObj != null) playerCamera = camObj.GetComponent<Camera>();
        }
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var gamepad = Gamepad.current;

        // Bloqueo / desbloqueo del cursor
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Rotacion con raton y con el stick derecho del gamepad.
        float yaw = 0f;
        float pitchDelta = 0f;

        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            var lookDelta = mouse.delta.ReadValue();
            yaw += lookDelta.x * mouseSensitivity;
            pitchDelta -= lookDelta.y * mouseSensitivity;
        }

        if (gamepad != null)
        {
            var stick = gamepad.rightStick.ReadValue();
            yaw += stick.x * gamepadLookSpeed * Time.deltaTime;
            pitchDelta -= stick.y * gamepadLookSpeed * Time.deltaTime;
        }

        transform.Rotate(Vector3.up * yaw);
        pitch = Mathf.Clamp(pitch + pitchDelta, -90f, 90f);
        if (playerCamera != null)
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // Movimiento WASD, flechas y stick izquierdo del gamepad.
        float h = 0f; // A/D
        float v = 0f; // W/S
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
        }

        if (gamepad != null)
        {
            var stick = gamepad.leftStick.ReadValue();
            h += stick.x;
            v += stick.y;
        }

        h = Mathf.Clamp(h, -1f, 1f);
        v = Mathf.Clamp(v, -1f, 1f);

        Vector3 move = transform.right * h + transform.forward * v;
        if (move.sqrMagnitude > 1f) move.Normalize();
        bool isMoving = new Vector2(h, v).sqrMagnitude > 0.01f;
        if (animator != null && animator.runtimeAnimatorController != null && HasParam("isWalking"))
            animator.SetBool("isWalking", isMoving);
        move *= moveSpeed;

        // Gravedad + salto con espacio o boton norte del gamepad.
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        bool jumpPressed = (kb != null && kb.spaceKey.wasPressedThisFrame) ||
                           (gamepad != null && gamepad.buttonNorth.wasPressedThisFrame);
        if (jumpPressed && controller.isGrounded)
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }
}
