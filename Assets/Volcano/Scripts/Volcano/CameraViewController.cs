using UnityEngine;
using UnityEngine.InputSystem;

public class CameraViewController : MonoBehaviour
{
    [SerializeField] private Camera[] cameras;
    [SerializeField] private GameObject playerRoot;

    private void Awake()
    {
        SetCamera(0);
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            SetCamera(0);

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
            SetCamera(1);

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
            SetCamera(2);

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
            ActivateFirstPerson();
    }

    public void SetCamera(int index)
    {
        if (cameras == null || index < 0 || index >= cameras.Length)
            return;

        if (playerRoot != null)
            playerRoot.SetActive(false);

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
                cameras[i].gameObject.SetActive(i == index);
        }
    }

    public void ActivateFirstPerson()
    {
        if (playerRoot == null)
            return;

        if (cameras != null)
        {
            foreach (Camera cam in cameras)
            {
                if (cam != null)
                    cam.gameObject.SetActive(false);
            }
        }

        playerRoot.SetActive(true);
    }
}
