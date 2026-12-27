using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerPilot : MonoBehaviour
{
    AircraftController craft; WeaponController weapons;
    F14WingSweep wingSweep;
    void Awake()
    {
        craft = GetComponent<AircraftController>();
        weapons = GetComponent<WeaponController>();
        wingSweep = GetComponent<F14WingSweep>();
    }

    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb == null || mouse == null || !GameManager.I.CanFight)
        {
            craft.pitch = craft.roll = craft.yaw = craft.throttle = 0;
            if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, false);
            return;
        }
        float Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
        craft.pitch = Axis(kb.wKey.isPressed, kb.sKey.isPressed);   // 想要飛行搖桿式可對調
        craft.roll = Axis(kb.aKey.isPressed, kb.dKey.isPressed);
        craft.yaw = Axis(kb.eKey.isPressed, kb.qKey.isPressed);
        craft.throttle = Axis(kb.leftShiftKey.isPressed, kb.leftCtrlKey.isPressed);
        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > .01f) craft.AdjustSpeed(wheel);
        if (wingSweep && kb.tabKey.wasPressedThisFrame) wingSweep.Toggle();

        if (kb.digit1Key.wasPressedThisFrame) weapons.missileSelected = false;
        if (kb.digit2Key.wasPressedThisFrame) weapons.missileSelected = true;
        if (kb.cKey.wasPressedThisFrame)
            GetComponent<CountermeasureController>().TryDeploy();

        bool firingGun = mouse.leftButton.isPressed && !weapons.missileSelected;
        if (AudioManager.I) AudioManager.I.SetGunFiring(weapons, firingGun);
        if (firingGun) weapons.FireGun();
        if (kb.spaceKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
            (weapons.missileSelected && mouse.leftButton.wasPressedThisFrame)) weapons.FireMissile();
    }
}
