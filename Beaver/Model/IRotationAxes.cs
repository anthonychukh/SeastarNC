using Rhino.Geometry;

namespace Seastar
{
    /// <summary>
    /// Common contract for a rotational-axes mechanism mounted to the end
    /// effector. SeastarNC's two built-in implementations are the Shaoping
    /// Bai SPM (3-leg spherical parallel manipulator) and a generic Euler
    /// stack (XYZ / ZXZ orders). New mechanisms (hexapods, gimbals, robot
    /// wrists) drop in without modifying Gcode emission or path preview.
    /// </summary>
    public interface IRotationAxes
    {
        /// <summary>
        /// Inverse-kinematic solve. Returns true if the orientation is in
        /// the workspace, false otherwise. The three angles are in radians.
        /// </summary>
        bool TryResolve(Plane target, out double a, out double b, out double c);

        /// <summary>Workspace check without committing internal state.</summary>
        bool IsInWorkspace(Plane target);

        /// <summary>Origin of the mechanism's home / reference plane.</summary>
        Plane HomePlane { get; }

        /// <summary>
        /// Origin of the mount plane (where the mechanism attaches to its
        /// linear stage). Updated by TryResolve.
        /// </summary>
        Plane MountPlane { get; }
    }
}
