using Il2CppInterop.Runtime;
using Il2CppMegagon.Downhill.Cameras;
using Il2CppMegagon.Downhill.Vehicle.Controller;
using LMDDrone.Audio;
using LMDDrone.Controls;
using LMDDrone.Game;
using LMDDrone.Visual;
using UnityEngine;

namespace LMDDrone.Flight;

// Flyer's launch and way back: the drone taken off the bike, and flown home and handed back to the game.
internal sealed partial class Flyer
{
    private const float ReturnSeconds = 0.5f;

    /// <summary>Static's full stays this long after the game's camera is back: it answers on physics steps, and takes two to settle.</summary>
    private const float StaticHeldSeconds = 0.15f;
    private const float StaticMostSeconds = 0.4f;

    /// <summary>Metres a frame under which the game's camera has settled.</summary>
    private const float CameraStill = 0.01f;

    /// <summary>Where the rider carries it, from the bike's origin, and how far above it the lift goes.</summary>
    private const float BackHeight = 1.45f;
    private const float BackBehind = 0.25f;
    private const float LiftHeight = 5f;

    /// <summary>Where the picture starts: up and behind, looking back at the rider.</summary>
    private const float StartHeight = 6f;
    private const float StartBack = 5f;
    private const float StartLookDown = 35f;
    private const float StartClimb = 2f;

    /// <summary>Frames the game's camera gets to bring the ground back, as a floor: it came in within 30 ms in every test.</summary>
    private const int ReturnFrames = 3;
    private const int ReturnFramesMost = 60;
    private int _returnFrames;
    private bool _bikeFree;
    private Vector3 _lastCameraAt;
    private int _stillFrames;
    private float _clearFrom = -1f;

    private void UpdateReturning()
    {
        _returnFrames++;

        // Held at full until the game's camera has found its feet (it eases in from its own smoothed place), then it clears as it came in.
        var cameraAt = _camera != null ? _camera.transform.position : Vector3.zero;
        _stillFrames = (cameraAt - _lastCameraAt).sqrMagnitude < CameraStill * CameraStill ? _stillFrames + 1 : 0;
        _lastCameraAt = cameraAt;
        if (_clearFrom < 0f && ((_phaseTime >= StaticHeldSeconds && _stillFrames >= 3) || _phaseTime >= StaticMostSeconds))
        {
            _clearFrom = _phaseTime;
        }

        var clearing = _clearFrom < 0f ? 0f : (_phaseTime - _clearFrom) / (CutSeconds * 0.5f);
        if (clearing >= 1f)
        {
            _feed.Hide();
        }
        else
        {
            _feed.Static(clearing <= 0f ? CutStaticPeak : Mathf.Sin((1f - clearing) * Mathf.PI * 0.5f) * CutStaticPeak);
        }

        if (!_bikeFree && _returnFrames >= ReturnFrames)
        {
            // The ground is there or a few frames away. The bike only needs its rays to find it.
            if (Physics.Raycast(_bike.transform.position + Vector3.up, Vector3.down, 3f, Collision.Mask, QueryTriggerInteraction.Ignore) || _returnFrames > ReturnFramesMost)
            {
                BikeHold.On = false;
                OtherMods.HoldFreestyler(false);
                Hud.HideGamePanels(false);
                _bikeFree = true;
            }
        }

        _phaseTime += Time.deltaTime;
        if (_bikeFree && _phaseTime >= ReturnSeconds && clearing >= 1f)
        {
            _model.Show(false);
            _motors.Stop();
            Phase = Phase.Grounded;

            // It never moved: it can go again at once.
            _stoppedSince = Time.time - StoppedFor;
        }
    }

    private void Launch()
    {
        if (!_limitsKnown)
        {
            _limits = new Limits(Level.FindTerrain(_bike.transform.position));
            _campHeight = Level.CampHeight(_bike.transform.position.y);
            _limitsKnown = true;
        }

        BuildVisuals();
        Hud.ShowHint(false);
        _fromBreak = GameState.Resting;
        Hud.HideGamePanels(true);
        BikeHold.On = true;
        OtherMods.HoldFreestyler(true);
        var heading = Quaternion.Euler(0f, GameState.Heading(_bike), 0f);
        var bike = _bike.transform.position;
        _from = bike + Vector3.up * BackHeight - heading * Vector3.forward * BackBehind;
        _to = _from + Vector3.up * LiftHeight;
        _position = bike + Vector3.up * StartHeight - heading * Vector3.forward * StartBack;
        _velocity = Vector3.up * StartClimb;
        _view = heading * Quaternion.Euler(StartLookDown, 0f, 0f);
        _stepsOwed = 0f;
        _phaseTime = 0f;
        Static = 0f;

        _model.ShadowOnly(false);
        _model.PropsOnly(false);
        _model.Place(_from, heading, ShownScale);
        _model.Show(true);
        _motors.Start();
        Phase = Phase.Lifting;
    }

    private void GiveBackAndReturn()
    {
        GiveBack();

        // The game's camera takes a frame or two to find its feet: they go by behind the static, at its full.
        _feed.Static(CutStaticPeak);
        var bike = _bike.transform.position;
        var heading = Quaternion.Euler(0f, GameState.Heading(_bike), 0f);
        _to = bike + Vector3.up * BackHeight - heading * Vector3.forward * BackBehind;
        _from = _to + Vector3.up * LiftHeight;
        _model.ShadowOnly(false);
        _model.PropsOnly(false);
        _model.Place(_from, heading, ShownScale);
        _model.Show(true);
        _phaseTime = 0f;
        _returnFrames = 0;
        _bikeFree = false;
        _clearFrom = -1f;
        _stillFrames = 0;
        _lastCameraAt = _camera != null ? _camera.transform.position : Vector3.zero;
        Phase = Phase.Returning;
    }

    private void LateReturning()
    {
        _model.Place(Vector3.Lerp(_from, _to, Eased(Mathf.Clamp01(_phaseTime / ReturnSeconds))), Quaternion.Euler(0f, GameState.Heading(_bike), 0f), ShownScale);
        _model.Spin(0.4f, Time.deltaTime);
    }

    private void BuildVisuals()
    {
        _feed.Build();
        if (!_model.Built)
        {
            _model.Build(ModelMaterial());
        }
    }

    /// <summary>A lit material of the game's, for the model to take its light and fog.</summary>
    private Material ModelMaterial()
    {
        var shader = Shader.Find("Standard");
        if (shader != null)
        {
            return new Material(shader);
        }

        var bike = _bike.GetComponentInChildren<SkinnedMeshRenderer>(true);
        return new Material(bike.sharedMaterial);
    }
}
