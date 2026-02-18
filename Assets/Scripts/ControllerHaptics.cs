using UnityEngine;
using UnityEngine.XR;

public static  class ControllerHaptics
{
    // Call this function to vibrate the controller
    public static void TriggerVibration(XRNode node, float amplitude = 0.5f, float duration = 0.1f)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);

        if (device.isValid)
        {
            HapticCapabilities capabilities;
            if (device.TryGetHapticCapabilities(out capabilities) && capabilities.supportsImpulse)
            {
                device.SendHapticImpulse(0u, amplitude, duration);
            }
        }
    }
}