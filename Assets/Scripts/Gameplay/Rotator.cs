using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Continuously rotating part (spinner arm, rotating disc). Angle is a function of network time.</summary>
    public class Rotator : MonoBehaviour, IRotatingPart, IMovingSurface
    {
        public Transform Part;
        public Vector3 LocalAxis = Vector3.up;
        public float DegreesPerSecond = 90f;
        Quaternion _rest;

        public Vector3 WorldAngularVelocityDeg => Part.TransformDirection(LocalAxis) * DegreesPerSecond;
        public Vector3 Pivot => Part.position;

        void Reset() => Part = transform;
        void Awake() => _rest = Part.localRotation;
        public void Pose(float time) => Part.localRotation = _rest * Quaternion.AngleAxis(DegreesPerSecond * time % 360f, LocalAxis);
    }
}
