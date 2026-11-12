using Il2CppInterop.Runtime;
using Il2CppMegagon.Downhill.Cameras;
using Il2CppMegagon.Downhill.Vehicle.Controller;
using LMDDrone.Audio;
using LMDDrone.Controls;
using LMDDrone.Game;
using LMDDrone.Visual;
using UnityEngine;

namespace LMDDrone.Flight;

// Flyer's phases, one step each: on the ground, cutting in, flying (with the mode switch and landing), lifted, cutting out.
internal sealed partial class Flyer
{
    /// <summary>Frames for the mods set aside to have let go of the camera, which they do in their own late update.</summary>
    private const int HandOverFrames = 2;

    /// <summary>On its back this close to the ground and still this long, an Advanced quad is put upright.</summary>
    private const float UpsideDownClearance = 0.5f;
    private const float UpsideDownSeconds = 1.5f;
    private float _upsideDownFor;

    /// <summary>Back on the bike now, at once, from any phase: a restart, a quit or the mod going off.</summary>
    public void Land()
    {
        if (Phase == Phase.Grounded)
        {
            return;
        }

        if (_taken)
        {
            GiveBack();
        }

        OtherMods.PauseCamera(false);
        OtherMods.HoldFreestyler(false);
        Hud.HideGamePanels(false);
        _feed.Hide();
        _model.Show(false);
        _motors.Stop();
        BikeHold.On = false;
        Phase = Phase.Grounded;
        _stoppedSince = -1f;
    }

    private void UpdateGrounded()
    {
        CanLaunch = false;
        Hud.NoteRide(GameState.Crashed(_bike), GameState.Speed(_bike));
        // At a resting place, the drone goes from the break; around it, before or after one, Y and the place are the game's.
        var resting = GameState.Resting;
        if (!Config.Enabled || !GameState.Riding || GameState.MenuOpen || GameState.Crashed(_bike) || GameState.Airborne(_bike) || GameState.Speed(_bike) >= StoppedSpeed || Hud.FinishShowing
            || (!resting && GameState.NearRest(_bike.transform.position)))
        {
            _stoppedSince = -1f;
            Hud.ShowHint(false);
            return;
        }

        if (_stoppedSince < 0f)
        {
            _stoppedSince = Time.time;
        }

        CanLaunch = Time.time - _stoppedSince >= StoppedFor;
        Hud.ShowHint(Time.time - _stoppedSince >= Hud.HintAfter && (Hud.Ridden || resting), resting);
        if (CanLaunch && Hud.LaunchPressed)
        {
            Launch();
        }
    }

    /// <summary>
    /// The static rises to full, the views change over behind it (the camera mods let go of the camera, then the drone takes
    /// it), and only then does it clear: the game's own view never shows through between the two.
    /// </summary>
    private void UpdateCuttingIn(bool paused)
    {
        if (paused)
        {
            return;
        }

        var full = CutSeconds * 0.5f;
        if (!_taken)
        {
            _phaseTime = Mathf.Min(_phaseTime + Time.deltaTime, full);
            if (_phaseTime < full)
            {
                return;
            }

            if (_handOverFrames < 0)
            {
                OtherMods.PauseCamera(true);
                _handOverFrames = HandOverFrames;
            }
            else if (--_handOverFrames <= 0)
            {
                Take();
            }

            return;
        }

        _phaseTime += Time.deltaTime;
        if (_phaseTime >= CutSeconds)
        {
            _phaseTime = 0f;
            _feed.Static(0f);
            FlyOnBoard();
            Phase = Phase.Flying;
        }
    }

    private void UpdateFlying(bool paused)
    {
        if (!Config.Enabled || !GameState.Riding)
        {
            Land();
            return;
        }

        if (paused)
        {
            return;
        }

        if (Hud.BackPressed)
        {
            StartCutOut();
            return;
        }

        // Out of a break taken back by the game: there's nothing left to fly for.
        if (_fromBreak && !GameState.Resting)
        {
            StartCutOut();
            return;
        }

        if (Hud.ModePressed)
        {
            SwitchMode();
        }

        // The camera's tilt to its default and back, on LMD Alt Camera's reset button (Select / Delete). The readout's switch is in the settings only.
        if (Gamepad.Pressed(Gamepad.View) || Input.GetKeyDown(KeyCode.Delete))
        {
            (Config.FlightMode == FlightMode.Simple ? _simple.Tilt : _advanced.Tilt).Toggle();
        }

        // Nothing rights a quad on its back on the ground, so it rights itself after a moment.
        var onBack = Config.FlightMode == FlightMode.Advanced && (_advanced.Attitude * Vector3.up).y < 0f && _clearance < UpsideDownClearance && _velocity.sqrMagnitude < 1f;
        _upsideDownFor = onBack ? _upsideDownFor + Time.deltaTime : 0f;
        if (_upsideDownFor >= UpsideDownSeconds)
        {
            _advanced.Upright(ref _velocity);
            _upsideDownFor = 0f;
        }
    }

    private void SwitchMode()
    {
        Config.FlightMode = Config.FlightMode == FlightMode.Simple ? FlightMode.Advanced : FlightMode.Simple;
        Config.Save();
        EnterMode();
    }

    private void EnterMode()
    {
        if (Config.FlightMode == FlightMode.Simple)
        {
            _simple.Begin(_view);
        }
        else
        {
            _advanced.Begin(_view);
        }

        FlyOnBoard();
        ApplyLens();
    }

    /// <summary>On board, the model is its shadow. Or, by the setting, the props at the top of an Advanced picture.</summary>
    private void FlyOnBoard()
    {
        var props = Config.FlightMode == FlightMode.Advanced && Config.AdvancedPropsInView;
        _model.PropsOnly(props);
        _model.ShadowOnly(!props);
        _model.Show(true);
    }

    private void Lifted()
    {
        _handOverFrames = -1;
        Phase = Phase.CuttingIn;
    }

    private void StartCutOut()
    {
        _cutFrom = _feed.Shown;
        _phaseTime = 0f;
        Phase = Phase.CuttingOut;
    }
}
