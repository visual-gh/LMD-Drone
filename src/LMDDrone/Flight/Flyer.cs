using Il2CppInterop.Runtime;
using Il2CppMegagon.Downhill.Cameras;
using Il2CppMegagon.Downhill.Vehicle.Controller;
using LMDDrone.Audio;
using LMDDrone.Controls;
using LMDDrone.Game;
using LMDDrone.Visual;
using UnityEngine;

namespace LMDDrone.Flight;

internal enum Phase
{
    Grounded,

    /// <summary>Seen from the game's camera, rising off the rider. The bike is held.</summary>
    Lifting,

    /// <summary>The feed cutting in: the camera changes over behind the static.</summary>
    CuttingIn,

    Flying,

    /// <summary>Motors off, falling, the picture going.</summary>
    Crashing,

    /// <summary>The feed cutting out, on the way back.</summary>
    CuttingOut,

    /// <summary>The game's camera is back at the bike, with the drone coming down, and the bike waits for the ground under it.</summary>
    Returning,
}

/// <summary>Launch, the flight and the way back: the one place that knows what's taken from the game and gives it all back.</summary>
internal sealed partial class Flyer
{
    private const float StoppedSpeed = 0.5f;
    private const float StoppedFor = 0.5f;

    private const float LiftSeconds = 0.8f;
    private const float CutSeconds = 0.2f;
    private const float CrashSeconds = 0.6f;

    /// <summary>The model is hard to read at the game camera's distance at its real size. Only in the shots from outside.</summary>
    private const float ShownScale = 2.5f;

    private const float CutStaticPeak = 1f;

    private readonly SimpleFlight _simple = new();
    private readonly AdvancedFlight _advanced = new();
    private readonly Picture _picture = new();
    private readonly Feed _feed = new();
    private readonly DroneModel _model = new();
    private readonly Motors _motors = new();
    private Camera _camera;
    private BikeLocomotion _bike;
    private Limits _limits;
    private bool _limitsKnown;
    private float _campHeight;
    private float _stoppedSince = -1f;
    private float _phaseTime;
    private float _stepsOwed;
    private int _handOverFrames;
    private float _cutFrom;
    private bool _taken;
    private Vector3 _position;
    private Vector3 _velocity;
    private Quaternion _view = Quaternion.identity;
    private Vector3 _from;
    private Vector3 _to;
    private float _clearance;
    private bool _wasPaused;
    private bool _fromBreak;

    public Phase Phase { get; private set; }

    public Vector3 Position => _position;
    public Vector3 Velocity => _velocity;
    public Quaternion View => _view;
    public FlightMode Mode => Config.FlightMode;

    /// <summary>Where the drone is drawn, which isn't always the camera: on board, the camera sits ahead of the frame.</summary>
    public Vector3 DronePosition => _model.Position;

    public Quaternion DroneRotation => _model.Rotation;

    /// <summary>How far into the signal limit it is, 0..1.</summary>
    public float Static { get; private set; }

    /// <summary>A launch would be taken now: a stopped bike in a ride, nothing else going on.</summary>
    public bool CanLaunch { get; private set; }

    public void Update()
    {
        if (!Find())
        {
            SelectButton.Block(false);
            Abandon();
            return;
        }

        if (GameState.Riding)
        {
            Proxies.Tick(Phase == Phase.Flying);
        }

        // Pause does not stop time in this game: a screen up is the signal, and only the flight's own timers read it.
        var paused = GameState.MenuOpen;
        SelectButton.Block(Phase == Phase.Flying && !paused);

        // The readout's toggle is for a clean picture: the hints go with it.
        Hud.ShowFlightHints(Phase == Phase.Flying && !paused && Config.Osd, _fromBreak);
        Hud.Update(Time.unscaledDeltaTime);
        if (Phase != Phase.Grounded && Phase != Phase.Returning)
        {
            Hud.HideGamePanels(true);
        }

        _motors.Pause(paused);
        if (paused)
        {
            _feed.Hide();
        }

        switch (Phase)
        {
            case Phase.Grounded:
                UpdateGrounded();
                break;
            case Phase.Lifting:
                Advance(paused, LiftSeconds, Lifted);
                break;
            case Phase.CuttingIn:
                UpdateCuttingIn(paused);
                break;
            case Phase.Flying:
                UpdateFlying(paused);
                break;
            case Phase.Crashing:
                Advance(paused, CrashSeconds, StartCutOut);
                break;
            case Phase.CuttingOut:
                Advance(paused, CutSeconds, GiveBackAndReturn);
                break;
            case Phase.Returning:
                UpdateReturning();
                break;
        }

        _wasPaused = paused;
    }

    public void LateUpdate()
    {
        switch (Phase)
        {
            case Phase.Lifting:
                _model.Place(Vector3.Lerp(_from, _to, Eased(_phaseTime / LiftSeconds)), Quaternion.Euler(0f, GameState.Heading(_bike), 0f), ShownScale);
                _model.Spin(Mathf.Lerp(0.2f, 0.7f, _phaseTime / LiftSeconds), Time.deltaTime);
                _motors.Update(_phaseTime / LiftSeconds * 0.7f, 0f, 0f, false, Time.deltaTime);
                break;
            case Phase.CuttingIn:
                _feed.Static(Mathf.Sin(Mathf.Clamp01(_phaseTime / CutSeconds) * Mathf.PI) * CutStaticPeak);
                if (_taken)
                {
                    HoldCamera();
                    Place();
                }

                break;
            case Phase.Flying:
                LateFlying();
                break;
            case Phase.Crashing:
                LateCrashing();
                break;
            case Phase.CuttingOut:
                // From the static already on screen (a crash's, the map edge's): a ramp from 0 flashed one clear frame.
                _feed.Static(Mathf.Max(_cutFrom, Mathf.Clamp01(_phaseTime / CutSeconds) * CutStaticPeak));
                if (_taken)
                {
                    HoldCamera();
                    Place();
                }

                break;
            case Phase.Returning:
                LateReturning();
                break;
        }
    }

    private void Advance(bool paused, float seconds, Action then)
    {
        if (paused)
        {
            return;
        }

        _phaseTime += Time.deltaTime;
        if (_phaseTime >= seconds)
        {
            _phaseTime = 0f;
            then();
        }
    }

    /// <summary>The level has gone with the flight in it: nothing is left to give back but the hold and the other mods.</summary>
    private void Abandon()
    {
        if (Phase != Phase.Grounded)
        {
            _taken = false;
            _picture.End();
            _feed.Hide();
            _model.Show(false);
            _motors.Stop();
            OtherMods.PauseCamera(false);
            OtherMods.HoldFreestyler(false);
            BikeHold.On = false;
            Phase = Phase.Grounded;
        }

        CanLaunch = false;
    }

    private static float Eased(float t) => t * t * (3f - 2f * t);
}
