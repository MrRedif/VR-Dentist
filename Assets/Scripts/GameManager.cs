using MarchingCubes;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public class GameManager : MonoBehaviour
{
    [SerializeField] private XROrigin _xrOrigin;
    [SerializeField] private Transform _targetAnchor; // Oyuncunun kafasý


    [SerializeField] SDFVisualizer sdfVisualizer;
    [SerializeField] Transform rotorHoldPoint;
    Vector3 initialDrillScale;
    float initialGridScale;
    float zoom = 1f;
    void Awake()
    {
        initialDrillScale = rotorHoldPoint.localScale;
        initialGridScale = sdfVisualizer.gridScale;
        var aButton = InputSystem.actions.FindAction("AButton");
        aButton.performed += ctx => 
        {
            zoom += 0.1f;
            sdfVisualizer.UpdateGridScale(initialGridScale * zoom); // Daha yüksek çözünürlük
            rotorHoldPoint.localScale = initialDrillScale * zoom; // Rotoru da ölçeklendir
        };

        var bButton = InputSystem.actions.FindAction("BButton");
        bButton.performed += ctx =>
        {
            Recenter();
        };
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
}
