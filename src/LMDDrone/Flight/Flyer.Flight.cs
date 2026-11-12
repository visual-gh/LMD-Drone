using Il2CppInterop.Runtime;
using Il2CppMegagon.Downhill.Cameras;
using Il2CppMegagon.Downhill.Vehicle.Controller;
using LMDDrone.Audio;
using LMDDrone.Controls;
using LMDDrone.Game;
using LMDDrone.Visual;
using UnityEngine;

namespace LMDDrone.Flight;

// Flyer's flight: the physics steps (grip, knocks, crash) and the drone and its picture placed each frame.
internal sealed partial class Flyer
{
    /// <summary>Physics steps per second. A step this short keeps a flip true at any frame rate.</summary>
    private const float StepRate = 240f;
    private const int MostSteps = 16;

    /// <summary>The shadow, over life size: under the sun's soft edge a thing this small at life size leaves nothing to see (measured: nothing at 1.5, a soft patch at 3).</summary>
    private const float ShadowScale = 3f;

    /// <summary>A hit harder than this ends an Advanced flight.</summary>
    private const float CrashSpeed = 8f;
    private const float AdvancedBounce = 0.35f;

    /// <summary>Slower than this into something, a contact doesn't tip the quad. A surface facing up this much is ground to stand on.</summary>
    private const float KnockFrom = 1f;
    private const float GroundFrom = 0.6f;

    /// <summary>Ground friction per second, near idle and under power, and the speed under which a disarmed quad is still.</summary>
    private const float IdleThrust = 0.25f;
    private const float GripIdle = 12f;
    private const float GripPowered = 1.5f;
    private const float RestSpeed = 0.4f;

    /// <summary>How far ahead the drone looks for ground, for the haze and the ground effect.</summary>
    private const float GroundReach = 70f;
    private const float LimitStaticMost = 0.35f;

    /// <summary>Simple's props: hover's thrust when still, and the speed past which they show full blast.</summary>
    private const float HoverThrust = 0.2f;
    private const float SpeedForBlast = 20f;

    /// <summary>The frame from the camera in Advanced: the camera up front, between and under the front props, as on a real quad.</summary>
    private static readonly Vector3 FrameFromCamera = new(0f, -0.012f, -0.125f);

    private void LateFlying()
    {
        HoldCamera();
        var paused = GameState.MenuOpen;
        if (!paused)
        {
            Integrate(PilotInput.Read());
        }

        Place();
        var dt = Time.deltaTime;
        _picture.Update(_clearance, dt);
        if (paused)
        {
            return;
        }

        _feed.Static(Static * Static * LimitStaticMost);
        var advanced = Config.FlightMode == FlightMode.Advanced;
        if (advanced)
        {
            _motors.Update(_advanced.Thrust, Mathf.Clamp01(_advanced.Rate.magnitude / 600f), _velocity.magnitude, true, dt, _advanced.Armed);
            if (Config.AdvancedPropsInView)
            {
                _model.Place(_position + _advanced.Attitude * FrameFromCamera, _advanced.Attitude, 1f);
                _model.Spin(_advanced.Armed ? Mathf.Max(0.2f, _advanced.Thrust) : _advanced.Thrust, dt);
            }
            else
            {
                _model.Place(_position, _advanced.Attitude, ShadowScale);
                _model.Spin(_advanced.Armed ? Mathf.Max(0.2f, _advanced.Thrust) : _advanced.Thrust, dt);
            }
        }
        else
        {
            _model.Place(_position, Quaternion.Euler(0f, _simple.Yaw, 0f), ShadowScale);
            // Simple has no throttle: hovering still is slow blades, cruising is the disc.
            _model.Spin(Mathf.Clamp01(HoverThrust + _velocity.magnitude / SpeedForBlast), dt);
            _motors.Update(Mathf.Clamp01(0.3f + _velocity.magnitude / 40f), 0f, _velocity.magnitude, false, dt);
        }

        _feed.ShowReadout(Config.Osd);
        if (Config.Osd)
        {
            var toBike = _bike.transform.position - _position;
            var ahead = _view * Vector3.forward;
            var angle = Mathf.DeltaAngle(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Mathf.Atan2(toBike.x, toBike.z) * Mathf.Rad2Deg);
            _feed.Readout(Config.FlightMode, Config.AltitudeFrom == AltitudeFrom.Camp ? _position.y - _campHeight : -toBike.y, _velocity.magnitude, toBike.magnitude, angle);
        }
    }

    private void LateCrashing()
    {
        var dt = Time.deltaTime;
        if (!GameState.MenuOpen)
        {
            _advanced.Tumble(ref _velocity, dt);
            Collision.Move(ref _position, ref _velocity, dt, AdvancedBounce);
            _view = _advanced.View;
            _model.Place(_position, _advanced.Attitude, ShadowScale);
        }

        // Also under a pause (its timer stands still): a pause mustn't clear a crashed picture.
        _feed.Static(Mathf.Clamp01(_phaseTime / CrashSeconds) * 0.9f + 0.1f);

        HoldCamera();
        Place();
    }

    private void Integrate(in PilotInput input)
    {
        _stepsOwed = Mathf.Min(_stepsOwed + Time.deltaTime * StepRate, MostSteps);
        var dt = 1f / StepRate;
        var advanced = Config.FlightMode == FlightMode.Advanced;
        _clearance = Collision.Clearance(_position, GroundReach);
        while (_stepsOwed >= 1f)
        {
            _stepsOwed -= 1f;
            if (advanced)
            {
                _advanced.Step(input, ref _velocity, _clearance, dt);
            }
            else
            {
                _simple.Step(input, _position, ref _velocity, dt);
            }

            var push = _limits.Push(_position, out var past);
            Static = past;
            _velocity += push * dt;
            var before = _velocity;
            var hit = Collision.Move(ref _position, ref _velocity, dt, advanced ? AdvancedBounce : 0f);
            if (advanced && hit > 0f)
            {
                var normal = (_velocity - before).normalized;
                if (hit > CrashSpeed && Config.AdvancedCrashes)
                {
                    Crash(hit);
                    return;
                }

                // Resting contact isn't a knock: only a real hit tips it.
                if (hit > KnockFrom)
                {
                    _advanced.Knock(normal, hit);
                }

                if (Collision.LastNormal.y > GroundFrom)
                {
                    Grip(Collision.LastNormal, dt);
                }
            }
        }

        _position = _limits.Clamp(Collision.PushOut(_position));
        _view = advanced ? _advanced.View : _simple.View;
    }

    /// <summary>
    /// On the ground the frame skids and stops, as a quad's feet do: with the motors near idle it grips, and once disarmed and slow it sits still,
    /// settled on the surface. Without it, nothing held it: it slid down every slope and never landed.
    /// </summary>
    private void Grip(Vector3 ground, float dt)
    {
        var along = _velocity - ground * Vector3.Dot(_velocity, ground);
        var grip = _advanced.Thrust < IdleThrust ? GripIdle : GripPowered;
        _velocity -= along * FlightMaths.Lag(1f / grip, dt);
        if (!_advanced.Armed && _velocity.sqrMagnitude < RestSpeed * RestSpeed)
        {
            _velocity = Vector3.zero;
            _advanced.Settle(ground, dt);
        }
    }

    private void Crash(float speed)
    {
        _advanced.Spin(speed);
        _motors.Stop();
        _phaseTime = 0f;
        Phase = Phase.Crashing;
    }
}
