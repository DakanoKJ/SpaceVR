using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Запечённая конфигурация миссии: маршрут, маяки данных, реактор и параметры стыковки.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceVR/Mission Config", fileName = "Mission_DataDelivery")]
    public class MissionConfig : ScriptableObject
    {
        [Header("Маршрут и маяки данных")]
        public int beaconCount = 3;
        public float firstBeaconDistance = 4800f;
        public float legDistance = 6200f;
        public float finalStationLegDistance = 7200f;
        public float minTurnYawDeg = 28f;
        public float maxTurnYawDeg = 48f;
        public float maxTurnPitchDeg = 16f;
        public float maxRoutePitchDeg = 20f;
        public int routeSeed = 4077;
        public float beaconScanRadius = 115f;
        public float beaconDownloadDuration = 3.5f;
        public float beaconDecayRate = 0.15f;

        [Header("Нестабильный реактор")]
        public float baseDecayRate = 0.24f;
        public float boostDecayMultiplier = 1.6f;
        public float collisionStabilityPenalty = 12f;
        public float purgeRestoreAmount = 18f;
        public float purgeCooldown = 15f;

        [Header("Стыковка и станция")]
        public float stationDistance = 12000f;
        public float hangarLength = 160f;
        public float hangarWidth = 60f;
        public float hangarHeight = 32f;
        public float approachDistance = 650f;
        public float maxDockingSpeed = 90f;
        public float maxDockingAngle = 65f;
        public float captureRadius = 32f;
        public float captureDepth = 65f;
        public float waypointTextUpdateRate = 10f;
    }
}
