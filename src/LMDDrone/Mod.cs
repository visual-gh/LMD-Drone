using LMDDrone.Controls;
using LMDDrone.Flight;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(LMDDrone.Mod), "LMD Drone", LMDDrone.Mod.Version, "Visual")]
[assembly: MelonGame("Megagon Industries", "Lonely Mountains: Downhill")]

namespace LMDDrone;

public class Mod : MelonMod
{
    public const string Version = "1.1.0";

    internal static MelonLogger.Instance Log { get; private set; }

    internal static Flyer Flyer { get; private set; }

    /// <summary>For other mods: the drone is out, from launch until it's back on the bike.</summary>
    public static bool Flying => Flyer != null && Flyer.Phase != Phase.Grounded;

    /// <summary>The drone's place in the world while <see cref="Flying"/>.</summary>
    public static Vector3 Position => Flyer?.DronePosition ?? Vector3.zero;

    public static Quaternion Rotation => Flyer?.DroneRotation ?? Quaternion.identity;

    public override void OnInitializeMelon()
    {
        Log = LoggerInstance;
        Config.Init();
        Flyer = new Flyer();
        Log.Msg("LMD Drone " + Version + ": stopped on a trail, Y launches. Settings: UserData\\LMDDrone.cfg");
    }

    public override void OnUpdate()
    {
        Gamepad.Poll();
        if (Input.GetKeyDown(KeyCode.F11))
        {
            Config.Reload();
        }

        Flyer.Update();
    }

    public override void OnLateUpdate() => Flyer.LateUpdate();
}
