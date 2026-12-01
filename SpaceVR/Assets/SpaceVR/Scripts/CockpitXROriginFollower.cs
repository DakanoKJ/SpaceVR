using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Keeps the XR Origin at the cockpit eye point without inheriting the ship
    /// prefab's model scale. Head tracking must remain 1 Unity unit per metre.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CockpitXROriginFollower : MonoBehaviour
    {
        public ShipFlightController ship;
        public Transform eyePoint;

        private void LateUpdate()
        {
            if (ship == null || eyePoint == null) return;

            transform.SetPositionAndRotation(
                eyePoint.position,
                Quaternion.LookRotation(ship.ForwardWorld, ship.UpWorld));
            transform.localScale = Vector3.one;
        }
    }
}
