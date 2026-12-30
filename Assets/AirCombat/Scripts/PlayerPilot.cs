using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPilot : MonoBehaviour
{
    AircraftController craft; WeaponController weapons;
    F14WingSweep wingSweep;
    ManeuverController maneuvers;
    void Awake()
    {
        craft = GetComponent<AircraftController>();
        weapons = GetComponent<WeaponController>();
        wingSweep = GetComponent<F14WingSweep>();
        maneuvers = GetComponent<ManeuverController>();
    }

    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb == null || !GameManager.I || !GameManager.I.CanFight)
        {
            craft.pitch = craft.roll = craft.yaw = craft.throttle = 0;
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        GameManager game = GameManager.I;
        NetworkAircraft networkAircraft = GetComponent<NetworkAircraft>();
        if (game.NetworkMenuOpen)
        {
            if (maneuvers && maneuvers.InputLocked) maneuvers.AbortBattle();
            craft.pitch = craft.roll = craft.yaw = craft.throttle = 0;
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        float Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
        bool flightLocked = maneuvers && maneuvers.InputLocked;
        if (flightLocked)
            craft.pitch = craft.roll = craft.yaw = craft.throttle = 0;
        else
        {
            craft.pitch = Axis(kb.wKey.isPressed, kb.sKey.isPressed);   // 想要飛行搖桿式可對調
            craft.roll = Axis(kb.aKey.isPressed, kb.dKey.isPressed);
            craft.yaw = Axis(kb.eKey.isPressed, kb.qKey.isPressed);
            craft.throttle = Axis(kb.leftShiftKey.isPressed, kb.leftCtrlKey.isPressed);
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > .01f) craft.AdjustSpeed(wheel);
            if (wingSweep && (!maneuvers || !maneuvers.AfterburnerActive) &&
                kb[HUDController.F14WingSweepKey].wasPressedThisFrame) wingSweep.Toggle();
        }

        if (!flightLocked && maneuvers)
        {
            int maneuverKey = kb.digit1Key.wasPressedThisFrame ? 1 :
                kb.digit2Key.wasPressedThisFrame ? 2 :
                kb.digit3Key.wasPressedThisFrame ? 3 :
                kb.digit4Key.wasPressedThisFrame ? 4 :
                kb.digit5Key.wasPressedThisFrame ? 5 : 0;
            if (maneuverKey != 0)
            {
                int rollDirection = kb.aKey.isPressed && !kb.dKey.isPressed ? -1 : 1;
                bool activated = maneuvers.TryActivate(maneuverKey, rollDirection);
                if (activated && game.IsNetworkBattle && networkAircraft && NetworkSession.I)
                {
                    if (NetworkSession.I.IsHost)
                        NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction,
                            new NetworkActionState
                            {
                                ownerId = networkAircraft.OwnerId,
                                action = (int)NetworkActionKind.Maneuver,
                                key = maneuverKey,
                                rollDirection = rollDirection,
                                startTime = NetworkSession.I.NetworkTime,
                                startPosition = transform.position,
                                startRotation = transform.rotation,
                                flightDirection = craft.FlightDirection,
                                speed = craft.Speed,
                                afterburner = maneuvers.AfterburnerActive,
                                wingsSwept = wingSweep && wingSweep.IsSwept
                            });
                    else
                        networkAircraft.RequestAction(NetworkActionKind.Maneuver, maneuverKey, rollDirection);
                }
            }
        }

        if (kb.tabKey.wasPressedThisFrame)
        {
            weapons.missileSelected = !weapons.missileSelected;
            if (game.IsNetworkBattle && networkAircraft && NetworkSession.I)
            {
                var mode = new NetworkActionState
                {
                    ownerId = networkAircraft.OwnerId,
                    action = (int)NetworkActionKind.WeaponMode,
                    key = weapons.missileSelected ? 1 : 0
                };
                if (NetworkSession.I.IsHost)
                    NetworkSession.I.SendToRemote(NetworkMessageType.PlayerAction, mode);
                else
                    networkAircraft.RequestAction(NetworkActionKind.WeaponMode,
                        weapons.missileSelected ? 1 : 0);
            }
        }
        if (kb.cKey.wasPressedThisFrame)
        {
            if (game.IsNetworkBattle && networkAircraft && !NetworkSession.I.IsHost)
                networkAircraft.RequestAction(NetworkActionKind.Countermeasure);
            else
                GetComponent<CountermeasureController>().TryDeploy();
        }

        bool firingGun = mouse != null && mouse.leftButton.isPressed && !weapons.missileSelected;
        if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, firingGun);
        if (firingGun)
        {
            if (game.IsNetworkBattle && networkAircraft && !NetworkSession.I.IsHost)
                networkAircraft.RequestAction(NetworkActionKind.Gun);
            else
                weapons.FireGun();
        }
        if (kb.spaceKey.wasPressedThisFrame ||
            (mouse != null && (mouse.rightButton.wasPressedThisFrame ||
                (weapons.missileSelected && mouse.leftButton.wasPressedThisFrame))))
        {
            if (game.IsNetworkBattle && networkAircraft && !NetworkSession.I.IsHost)
                networkAircraft.RequestAction(NetworkActionKind.Missile);
            else
                weapons.FireMissile();
        }
    }
}
