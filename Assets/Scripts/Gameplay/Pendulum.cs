using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Pendulum swing for the hammer: angle = amplitude * sin(2πft + phase). Driven by network time.</summary>
    public class Pendulum : MonoBehaviour, IRotatingPart
    {
        public Transform Part;
        public float Amplitude = 70f;
        public float Frequency = 0.45f;
        public float Phase;
        public Vector3 LocalAxis = Vector3.right;
        Quaternion _rest;
        float _angVel;

        public Vector3 WorldAngularVelocityDeg => Part.TransformDirection(LocalAxis) * _angVel;
        public Vector3 Pivot => Part.position;

        void Awake() => _rest = Part.localRotation;

        public void Pose(float t)
        {
            float w = 2 * Mathf.PI * Frequency;
            float a = Amplitude * Mathf.Sin(w * t + Phase);
            _angVel = Amplitude * w * Mathf.Cos(w * t + Phase);
            Part.localRotation = _rest * Quaternion.AngleAxis(a, LocalAxis);
        }
    }
}
