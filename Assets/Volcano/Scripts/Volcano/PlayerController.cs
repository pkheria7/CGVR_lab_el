using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float mouseSensitivity = 0.08f;

    private CharacterController characterController;
    private float verticalLookAngle;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
            return;

        float horizontal = 0f;
        float forward = 0f;

        if (Keyboard.current.aKey.isPressed) horizontal -= 1f;
        if (Keyboard.current.dKey.isPressed) horizontal += 1f;
        if (Keyboard.current.sKey.isPressed) forward -= 1f;
        if (Keyboard.current.wKey.isPressed) forward += 1f;

        Vector3 movement = transform.right * horizontal + transform.forward * forward;
        movement = Vector3.ClampMagnitude(movement, 1f);
        movement *= moveSpeed;
        movement.y = -2f;

        characterController.Move(movement * Time.deltaTime);

        if (Mouse.current.rightButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();

            transform.Rotate(0f, mouseDelta.x * mouseSensitivity, 0f);

            verticalLookAngle -= mouseDelta.y * mouseSensitivity;
            verticalLookAngle = Mathf.Clamp(verticalLookAngle, -80f, 80f);

            if (viewCamera != null)
                viewCamera.transform.localEulerAngles = Vector3.right * verticalLookAngle;
        }
    }
}
