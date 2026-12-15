using System.Collections.Generic;
using KnockoutKing.Characters;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Marks a surface that moves/rotates and should carry fighters standing on it.</summary>
    public interface IMovingSurface { }

    /// <summary>Gives the angular velocity (deg/s, world axis) of a rotating obstacle part, for knock direction.</summary>
    public interface IRotatingPart
    {
        Vector3 WorldAngularVelocityDeg { get; }
        Vector3 Pivot { get; }
    }

    public enum KnockMode { Radial, Sweep, Up }



}
