using UnityEngine;
using UnityEngine.XR;

namespace TowerDefence.AirForce
{
    // Controller vibration: one of the feedback modalities (alongside particles, spatial audio,
    // floating text and colour-coded placement).
    public static class AirHaptics
    {
        public static void Pulse(bool rightHand, float amplitude, float duration)
        {
            if (!XRSettings.isDeviceActive) return;
            var device = InputDevices.GetDeviceAtXRNode(rightHand ? XRNode.RightHand : XRNode.LeftHand);
            if (!device.isValid) return;
            if (device.TryGetHapticCapabilities(out var capabilities) && !capabilities.supportsImpulse) return;
            device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), Mathf.Max(.01f, duration));
        }

        public static void Both(float amplitude, float duration)
        {
            Pulse(true, amplitude, duration);
            Pulse(false, amplitude, duration);
        }
    }
}
