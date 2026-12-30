using System;
using UnityEngine;

[Serializable]
public sealed class ManeuverTuning
{
    public float boundaryMargin = 100f;
    public ManeuverProfile[] maneuvers = new ManeuverProfile[0];
    public AfterburnerProfile afterburner = new AfterburnerProfile();

    static ManeuverTuning instance;
    static bool loadAttempted;

    public static ManeuverTuning Current
    {
        get
        {
            if (loadAttempted) return instance;
            loadAttempted = true;
            TextAsset json = Resources.Load<TextAsset>("Data/maneuver_tuning");
            if (!json)
            {
                Debug.LogError("Missing Resources/Data/maneuver_tuning.json.");
                return null;
            }

            instance = JsonUtility.FromJson<ManeuverTuning>(json.text);
            if (instance == null)
                Debug.LogError("Could not parse Resources/Data/maneuver_tuning.json.", json);
            else if (!instance.IsValid)
            {
                Debug.LogError("Maneuver tuning contains missing, duplicate, or invalid values.", json);
                instance = null;
            }
            return instance;
        }
    }

    public bool IsValid
    {
        get
        {
            if (boundaryMargin < 0 || maneuvers == null || maneuvers.Length == 0 ||
                afterburner == null || !afterburner.IsValid) return false;
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (ManeuverProfile profile in maneuvers)
                if (profile == null || !profile.IsValid || !ids.Add(profile.id)) return false;
            return true;
        }
    }

    public ManeuverProfile Find(string id)
    {
        if (maneuvers == null) return null;
        foreach (ManeuverProfile profile in maneuvers)
            if (profile != null && profile.id == id) return profile;
        return null;
    }
}

[Serializable]
public sealed class ManeuverProfile
{
    public string id;
    public float minSpeedRatio, maxSpeedRatio = 1f, minAltitude, maxAltitude = 1200f, cooldown;
    public float[] phaseDurations = new float[0];
    public float[] bodyPitch = new float[0], bodyRoll = new float[0], heading = new float[0];
    public float[] flightPitch = new float[0], speedRatio = new float[0];
    public bool[] speedUsesMinimum = new bool[0];
    public float lateralOffset;

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrEmpty(id) || cooldown < 0 || minSpeedRatio < 0 ||
                maxSpeedRatio < minSpeedRatio || minAltitude < 0 || maxAltitude < minAltitude ||
                phaseDurations == null || phaseDurations.Length == 0 ||
                bodyPitch == null || bodyPitch.Length != phaseDurations.Length ||
                bodyRoll == null || bodyRoll.Length != phaseDurations.Length ||
                heading == null || heading.Length != phaseDurations.Length ||
                flightPitch == null || flightPitch.Length != phaseDurations.Length ||
                speedRatio == null || speedRatio.Length != phaseDurations.Length ||
                speedUsesMinimum == null || speedUsesMinimum.Length != phaseDurations.Length)
                return false;
            for (int i = 0; i < phaseDurations.Length; i++)
                if (!Finite(phaseDurations[i]) || phaseDurations[i] <= 0 ||
                    !Finite(bodyPitch[i]) || !Finite(bodyRoll[i]) || !Finite(heading[i]) ||
                    !Finite(flightPitch[i]) || !Finite(speedRatio[i]) || speedRatio[i] < 0)
                    return false;
            return Finite(cooldown) && Finite(minSpeedRatio) && Finite(maxSpeedRatio) &&
                Finite(minAltitude) && Finite(maxAltitude) && Finite(lateralOffset);
        }
    }

    static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

[Serializable]
public sealed class AfterburnerProfile
{
    public float duration = 4f, cooldown = 12f, speedMultiplier = 1.3f;
    public float accelerationMultiplier = 2f, pitchRateMultiplier = .85f;
    public float recoveryDuration = 2f, fieldOfViewOffset = 6f;
    public float flameLifetime = .32f, flameSpeedScale = .1f, flashDuration = .22f;

    public bool IsValid =>
        !float.IsNaN(duration) && !float.IsInfinity(duration) && duration > 0 &&
        !float.IsNaN(cooldown) && !float.IsInfinity(cooldown) && cooldown >= 0 &&
        !float.IsNaN(speedMultiplier) && !float.IsInfinity(speedMultiplier) && speedMultiplier >= 1 &&
        !float.IsNaN(accelerationMultiplier) && !float.IsInfinity(accelerationMultiplier) &&
            accelerationMultiplier > 0 &&
        !float.IsNaN(pitchRateMultiplier) && !float.IsInfinity(pitchRateMultiplier) &&
            pitchRateMultiplier > 0 &&
        !float.IsNaN(recoveryDuration) && !float.IsInfinity(recoveryDuration) && recoveryDuration >= 0 &&
        !float.IsNaN(fieldOfViewOffset) && !float.IsInfinity(fieldOfViewOffset) && fieldOfViewOffset >= 0 &&
        !float.IsNaN(flameLifetime) && !float.IsInfinity(flameLifetime) && flameLifetime > 0 &&
        !float.IsNaN(flameSpeedScale) && !float.IsInfinity(flameSpeedScale) && flameSpeedScale > 0 &&
        !float.IsNaN(flashDuration) && !float.IsInfinity(flashDuration) && flashDuration > 0;
}
