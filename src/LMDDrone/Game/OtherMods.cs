using System.Reflection;
using MelonLoader;

namespace LMDDrone.Game;

/// <summary>
/// Sets the other mods that read the pad or move the camera aside during a flight, the way LMD VR does it: by melon name and reflection, with no compile-time reference, so this
/// mod runs the same without them. Any failure means that mod just isn't set aside, and is said in the log.
/// </summary>
internal static class OtherMods
{
    private static object _altCameraState;
    private static MethodInfo _altCameraSuspend;
    private static MethodInfo _altCameraResume;
    private static PropertyInfo _altCameraSuspended;
    private static PropertyInfo _freestylerSetAside;
    private static PropertyInfo _vrHeadsetOn;
    private static MethodInfo _menuShow;
    private static bool _resolved;
    private static bool _pausedByUs;

    /// <summary>LMD VR has the headset on (its own flag, or, from an older LMD VR, Alt Camera put aside by something else).</summary>
    public static bool HeadsetOn
    {
        get
        {
            Resolve();
            try
            {
                if (_vrHeadsetOn != null)
                {
                    return (bool)_vrHeadsetOn.GetValue(null);
                }

                return !_pausedByUs && _altCameraSuspended != null && (bool)_altCameraSuspended.GetValue(_altCameraState);
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>A value as short text on screen, through LMD Mod Menu's Show Values (it draws only if the player turned that on).</summary>
    public static void ShowValue(string text)
    {
        Resolve();
        try
        {
            _menuShow?.Invoke(null, new object[] { text });
        }
        catch (Exception e)
        {
            _menuShow = null;
            Mod.Log.Warning("LMD Mod Menu can't show values: " + e.GetBaseException().Message);
        }
    }

    /// <summary>Freestyler reads the pad itself, from its first press of a stick.</summary>
    public static void HoldFreestyler(bool hold)
    {
        Resolve();
        try
        {
            _freestylerSetAside?.SetValue(null, hold);
        }
        catch (Exception e)
        {
            Mod.Log.Warning("LMD Freestyler can't be set aside: " + e.GetBaseException().Message);
        }
    }

    /// <summary>Sets Alt Camera aside or gives it back, once each way; never gives it back while LMD VR holds it.</summary>
    public static void PauseCamera(bool pause)
    {
        Resolve();
        if (pause == _pausedByUs)
        {
            return;
        }

        _pausedByUs = pause;
        try
        {
            if (!pause && _vrHeadsetOn != null && (bool)_vrHeadsetOn.GetValue(null))
            {
                return;
            }

            (pause ? _altCameraSuspend : _altCameraResume)?.Invoke(_altCameraState, null);
        }
        catch (Exception e)
        {
            Mod.Log.Warning("LMD Alt Camera can't be set aside: " + e.GetBaseException().Message);
        }
    }

    private static void Resolve()
    {
        if (_resolved)
        {
            return;
        }

        _resolved = true;
        try
        {
            var camera = MelonBase.RegisteredMelons.FirstOrDefault(m => m.Info.Name.StartsWith("Alternative Camera") || m.Info.Name == "LMD Alt Camera");
            if (camera != null)
            {
                _altCameraState = camera.GetType().GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(camera);
                _altCameraSuspend = _altCameraState?.GetType().GetMethod("SuspendOperation");
                _altCameraResume = _altCameraState?.GetType().GetMethod("ResumeOperation");
                _altCameraSuspended = _altCameraState?.GetType().GetProperty("Suspended");
                if (_altCameraSuspend == null || _altCameraResume == null)
                {
                    Mod.Log.Warning("Found LMD Alt Camera, but it can't be set aside.");
                }
            }

            var menu = MelonBase.RegisteredMelons.FirstOrDefault(m => m.Info.Name == "LMD Mod Menu");
            _menuShow = menu?.GetType().GetMethod("Show", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);

            var vr = MelonBase.RegisteredMelons.FirstOrDefault(m => m.Info.Name == "LMD VR");
            _vrHeadsetOn = vr?.GetType().GetProperty("HeadsetOn", BindingFlags.Static | BindingFlags.Public);

            var freestyler = MelonBase.RegisteredMelons.FirstOrDefault(m => m.Info.Name == "LMD Freestyler");
            if (freestyler != null)
            {
                _freestylerSetAside = freestyler.GetType().Assembly.GetType("LMDFreestyler.Game.GameState")?.GetProperty("SetAside", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (_freestylerSetAside == null)
                {
                    Mod.Log.Warning("Found LMD Freestyler, but it can't be set aside: it needs its latest version.");
                }
            }
        }
        catch (Exception e)
        {
            Mod.Log.Warning("Couldn't look for the other mods: " + e.GetBaseException().Message);
        }
    }
}
