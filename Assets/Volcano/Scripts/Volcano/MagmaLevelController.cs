using UnityEngine;
using UnityEngine.InputSystem;

public class MagmaLevelController : MonoBehaviour
{
    [SerializeField] private Transform magmaChamber;

    [SerializeField] private float minimumY = 1.0f;
    [SerializeField] private float maximumY = 2.0f;

    [SerializeField, Range(0f, 1f)]
    private float startingLevel = 0.5f;

    [SerializeField] private float keyboardSpeed = 0.35f;

    private Vector3 initialLocalPosition;
    private float currentLevel;

    private void Awake()
    {
        if (magmaChamber == null)
        {
            Debug.LogWarning("MagmaLevelController: Magma Chamber is not assigned.");
            enabled = false;
            return;
        }

        initialLocalPosition = magmaChamber.localPosition;
        currentLevel = startingLevel;
        ApplyLevel();
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        float direction = 0f;

        if (Keyboard.current.upArrowKey.isPressed)
            direction += 1f;

        if (Keyboard.current.downArrowKey.isPressed)
            direction -= 1f;

        if (direction != 0f)
        {
            SetLevel(currentLevel + direction * keyboardSpeed * Time.deltaTime);
        }
    }

    // We can connect a UI slider to this method later.
    public void SetLevel(float normalizedLevel)
    {
        currentLevel = Mathf.Clamp01(normalizedLevel);
        ApplyLevel();
    }

    private void ApplyLevel()
    {
        Vector3 newPosition = initialLocalPosition;
        newPosition.y = Mathf.Lerp(minimumY, maximumY, currentLevel);
        magmaChamber.localPosition = newPosition;
    }
}
