using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Toggles between the exterior volcano representation and the cutaway
/// (cross-section) representation. Only one representation is ever active.
/// </summary>
public class VolcanoViewController : MonoBehaviour
{
    [SerializeField] private GameObject exteriorVolcano;
    [SerializeField] private GameObject cutawayVolcano;

    private void Awake()
    {
        // Ensure exactly one representation is visible on startup.
        ShowExterior();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
        {
            ToggleView();
        }
    }

    /// <summary>Shows the exterior volcano and hides the cutaway.</summary>
    public void ShowExterior()
    {
        SetActiveVolcano(isExterior: true);
    }

    /// <summary>Shows the cutaway volcano and hides the exterior.</summary>
    public void ShowCutaway()
    {
        SetActiveVolcano(isExterior: false);
    }

    /// <summary>Switches to whichever representation is not currently active.</summary>
    public void ToggleView()
    {
        if (exteriorVolcano != null && exteriorVolcano.activeSelf)
        {
            ShowCutaway();
        }
        else
        {
            ShowExterior();
        }
    }

    private void SetActiveVolcano(bool isExterior)
    {
        if (exteriorVolcano != null)
        {
            exteriorVolcano.SetActive(isExterior);
        }

        if (cutawayVolcano != null)
        {
            cutawayVolcano.SetActive(!isExterior);
        }
    }
}
