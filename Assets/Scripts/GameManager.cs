using MarchingCubes;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;


public class GameManager : MonoBehaviour
{
    [SerializeField] private XROrigin _xrOrigin;
    [SerializeField] private Transform _targetAnchor; // Oyuncunun kafasý


    [SerializeField] SDFVisualizer sdfVisualizer;
    [SerializeField] Transform rotorHoldPoint;
    Vector3 initialDrillScale;
    float initialGridScale;
    float zoom = 1f;


    InputAction rightAxis;
    void Awake()
    {
        initialDrillScale = rotorHoldPoint.localScale;
        initialGridScale = sdfVisualizer.gridScale;
        var aButton = InputSystem.actions.FindAction("AButton");
        aButton.performed += ctx =>
        {
            Recenter();
        };

        var bButton = InputSystem.actions.FindAction("BButton");
        bButton.performed += ctx =>
        {
            sdfVisualizer.ResetVolume();
            zoom = 1f;
            ApplyZoom();

        };

        rightAxis = InputSystem.actions.FindAction("RightControlAxis");

    }

    public void Recenter()
    {

        if (_xrOrigin == null || _targetAnchor == null) return;

        // XROrigin'i hedefe ýþýnla ama kafanýn (Camera) merkezden kayýklýðýný hesaba kat
        _xrOrigin.MoveCameraToWorldLocation(_targetAnchor.position);

        // Rotasyonu da eþitlemek istersen:
        _xrOrigin.MatchOriginUpCameraForward(_targetAnchor.up, _targetAnchor.forward);

        Debug.Log("Kamera hedef noktaya hizalandý.");
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Application.Quit();
        }

        Vector2 input = rightAxis.ReadValue<Vector2>();

        if (input.y > 0.1f)
        {
            zoom += 0.5f * Time.deltaTime;
            ApplyZoom();
        }
        else if (input.y < -0.1f)
        {
            zoom = Mathf.Max(1f, zoom - 0.5f * Time.deltaTime);
            ApplyZoom();
        }
    }

    void ApplyZoom()
    {
        sdfVisualizer.UpdateGridScale(initialGridScale * zoom);
        rotorHoldPoint.localScale = initialDrillScale * zoom;
    }
}
