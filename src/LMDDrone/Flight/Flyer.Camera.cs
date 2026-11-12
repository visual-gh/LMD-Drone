using Il2CppInterop.Runtime;
using Il2CppMegagon.Downhill.Cameras;
using Il2CppMegagon.Downhill.Vehicle.Controller;
using LMDDrone.Audio;
using LMDDrone.Controls;
using LMDDrone.Game;
using LMDDrone.Visual;
using UnityEngine;

namespace LMDDrone.Flight;

// Flyer's hold on the game's camera: found, taken, placed before it culls, and given back as it was.
internal sealed partial class Flyer
{
    private PlayCamera _play;
    private float _baseFov;
    private float _baseNear;
    private Vector3 _basePosition;
    private Quaternion _baseRotation;
    private Camera.CameraCallback _preCull;
    private bool _preCullFailed;

    private void Take()
    {
        _baseFov = _camera.fieldOfView;
        _baseNear = _camera.nearClipPlane;
        _basePosition = _camera.transform.position;
        _baseRotation = _camera.transform.rotation;
        _taken = true;
        HoldCamera();
        _camera.nearClipPlane = 0.03f;
        _picture.Begin(_camera);
        _clearance = 0f;
        HookPreCull();
        if (Config.FlightMode == FlightMode.Simple)
        {
            _simple.Begin(_view);
        }
        else
        {
            _advanced.Begin(_view);
        }

        // The static clears on the view the flight starts from: a levelled quad's, in Advanced, not the launch's look down, which it then snapped from.
        _view = Config.FlightMode == FlightMode.Simple ? _simple.View : _advanced.View;
        ApplyLens();
        Place();
    }

    private void ApplyLens() => _camera.fieldOfView = Config.FlightMode == FlightMode.Simple ? Config.SimpleFov : Config.AdvancedFov;

    /// <summary>Other mods give the camera back to the game in their own late update: this is the last word on whose it is.</summary>
    private void HoldCamera()
    {
        if (_play != null && _play.enabled)
        {
            _play.enabled = false;
        }
    }

    private void GiveBack()
    {
        _taken = false;
        _picture.End();
        if (_camera != null)
        {
            // Back where the game left it: from the drone's place, its smoothing swooped down to the bike as the static cleared.
            _camera.fieldOfView = _baseFov;
            _camera.nearClipPlane = _baseNear;
            _camera.transform.SetPositionAndRotation(_basePosition, _baseRotation);
        }

        if (_play != null)
        {
            _play.enabled = true;
        }

        OtherMods.PauseCamera(false);
    }

    private void Place()
    {
        if (_camera != null)
        {
            _camera.transform.SetPositionAndRotation(_position, _view);
        }
    }

    /// <summary>Other scripts can still move the camera after the mods' late update, and a render shows the last word.</summary>
    private void HookPreCull()
    {
        if (_preCull != null || _preCullFailed)
        {
            return;
        }

        try
        {
            var callback = DelegateSupport.ConvertDelegate<Camera.CameraCallback>(new Action<Camera>(PreCull));
            Camera.onPreCull = Il2CppSystem.Delegate.Combine(Camera.onPreCull, callback).Cast<Camera.CameraCallback>();
            _preCull = callback;
        }
        catch (Exception e)
        {
            _preCullFailed = true;
            Mod.Log.Warning("the picture may run a frame behind: " + e.Message);
        }
    }

    /// <summary>Every camera comes through here, and a throw would go into the game's render.</summary>
    private void PreCull(Camera camera)
    {
        if (_taken && camera == _camera)
        {
            Place();
        }
    }

    /// <summary>The objects of the current level. A level load replaces them.</summary>
    private bool Find()
    {
        if (_play == null)
        {
            var found = GameObject.Find("PlayCamera(Clone)");
            _play = found == null ? null : found.GetComponent<PlayCamera>();
            if (_play == null)
            {
                return false;
            }

            _camera = _play.GetComponent<Camera>();
        }

        if (_bike == null)
        {
            var found = GameObject.Find("Bike(Clone)");
            _bike = found == null ? null : found.GetComponent<BikeLocomotion>();
            if (_bike == null)
            {
                return false;
            }

            GameState.NewBike();
            Proxies.Reset();
            Hud.NewLevel();
            _limitsKnown = false;
        }

        return true;
    }
}
