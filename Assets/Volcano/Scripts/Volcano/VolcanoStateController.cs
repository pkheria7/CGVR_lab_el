using UnityEngine;
using UnityEngine.InputSystem;

public class VolcanoStateController : MonoBehaviour
{
    [SerializeField] private GameObject smoke;
    [SerializeField] private GameObject eruptionParticles;
    [SerializeField] private GameObject lavaObjects;
    [SerializeField] private Light magmaLight;

    private void Awake()
    {
        SetDormant();
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.digit5Key.wasPressedThisFrame)
            SetDormant();

        if (Keyboard.current.digit6Key.wasPressedThisFrame)
            SetActive();

        if (Keyboard.current.digit7Key.wasPressedThisFrame)
            SetErupting();
    }

    public void SetDormant()
    {
        ApplyState(false, false, false, 0.5f);
    }

    public void SetActive()
    {
        ApplyState(true, true, false, 1.5f);
    }

    public void SetErupting()
    {
        ApplyState(true, true, true, 3f);
    }

    private void ApplyState(
        bool showSmoke,
        bool showLava,
        bool showEruption,
        float lightIntensity)
    {
        if (smoke != null) smoke.SetActive(showSmoke);
        if (lavaObjects != null) lavaObjects.SetActive(showLava);
        if (eruptionParticles != null) eruptionParticles.SetActive(showEruption);
        if (magmaLight != null) magmaLight.intensity = lightIntensity;
    }
}
