using UnityEngine;
using UnityEngine.InputSystem;

public class GeologicalLayerController : MonoBehaviour
{
    [SerializeField] private Transform[] geologicalLayers;
    [SerializeField] private float separationDistance = 1.0f;
    [SerializeField] private float movementSpeed = 6f;

    private Vector3[] originalLocalPositions;
    private bool isSeparated;
    private bool isAnimating;

    private void Awake()
    {
        if (geologicalLayers == null || geologicalLayers.Length == 0)
        {
            Debug.LogWarning("GeologicalLayerController: No layers assigned.");
            enabled = false;
            return;
        }

        originalLocalPositions = new Vector3[geologicalLayers.Length];

        for (int i = 0; i < geologicalLayers.Length; i++)
        {
            if (geologicalLayers[i] == null)
            {
                Debug.LogError($"GeologicalLayerController: Layer {i} is missing.");
                enabled = false;
                return;
            }

            originalLocalPositions[i] = geologicalLayers[i].localPosition;
        }
    }

    private void Update()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame)
                ToggleSeparation();

            if (Keyboard.current.rKey.wasPressedThisFrame)
                ResetLayers();
        }

        AnimateLayers();
    }

    public void ToggleSeparation()
    {
        isSeparated = !isSeparated;
        isAnimating = true;
    }

    public void ResetLayers()
    {
        isSeparated = false;
        isAnimating = true;
    }

    private void AnimateLayers()
    {
        if (!isAnimating)
            return;

        float middleIndex = (geologicalLayers.Length - 1) * 0.5f;
        bool settled = true;

        for (int i = 0; i < geologicalLayers.Length; i++)
        {
            Vector3 targetPosition = originalLocalPositions[i];

            if (isSeparated)
            {
                float separationOffset = (i - middleIndex) * separationDistance;
                targetPosition += Vector3.up * separationOffset;
            }

            geologicalLayers[i].localPosition = Vector3.Lerp(
                geologicalLayers[i].localPosition,
                targetPosition,
                Time.deltaTime * movementSpeed
            );

            if ((geologicalLayers[i].localPosition - targetPosition).sqrMagnitude > 0.0004f)
                settled = false;
        }

        // Stop touching the layers once the transition finishes, so the
        // TransformInspector (B/V/N/M/Z/X) can move them freely afterwards.
        if (settled)
            isAnimating = false;
    }
}
