using UnityEngine;
using UnityEngine.InputSystem;

public class TransformInspector : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float translationStep = 0.5f;
    [SerializeField] private float rotationStep = 15f;
    [SerializeField] private float scaleStep = 0.1f;

    private Vector3 originalLocalPosition;
    private Vector3 originalLocalEulerAngles;
    private Vector3 originalLocalScale;

    private void Awake()
    {
        if (target == null)
        {
            Debug.LogWarning("TransformInspector: No target assigned.");
            enabled = false;
            return;
        }

        CacheOriginalTransform();
    }

    private void Update()
    {
        if (Keyboard.current == null || target == null)
            return;

        if (Keyboard.current.bKey.wasPressedThisFrame)
            target.localPosition += Vector3.down * translationStep;

        if (Keyboard.current.vKey.wasPressedThisFrame)
            target.localPosition += Vector3.up * translationStep;

        if (Keyboard.current.nKey.wasPressedThisFrame)
            target.Rotate(0f, -rotationStep, 0f, Space.Self);

        if (Keyboard.current.mKey.wasPressedThisFrame)
            target.Rotate(0f, rotationStep, 0f, Space.Self);

        if (Keyboard.current.zKey.wasPressedThisFrame)
            ChangeScale(-scaleStep);

        if (Keyboard.current.xKey.wasPressedThisFrame)
            ChangeScale(scaleStep);
    }

    public void ResetTransform()
    {
        if (target == null)
            return;

        target.localPosition = originalLocalPosition;
        target.localEulerAngles = originalLocalEulerAngles;
        target.localScale = originalLocalScale;
    }

    private void ChangeScale(float amount)
    {
        Vector3 newScale = target.localScale + Vector3.one * amount;
        float minimumScale = 0.2f;

        newScale.x = Mathf.Max(minimumScale, newScale.x);
        newScale.y = Mathf.Max(minimumScale, newScale.y);
        newScale.z = Mathf.Max(minimumScale, newScale.z);
        target.localScale = newScale;
    }

    private void CacheOriginalTransform()
    {
        originalLocalPosition = target.localPosition;
        originalLocalEulerAngles = target.localEulerAngles;
        originalLocalScale = target.localScale;
    }
}
