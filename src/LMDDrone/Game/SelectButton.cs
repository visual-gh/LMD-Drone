using HarmonyLib;
using Il2CppRewired;
using LMDDrone.Controls;
using UnityEngine;

namespace LMDDrone.Game;

/// <summary>
/// Select is the camera tilt's reset while flying, and the game pauses on it (Rewired's UI_CANCEL is Start and Select on every pad). LMD Alt Camera keeps
/// Select from pausing while riding, but it's set aside during a flight, so this does the same then: the game's one read of the action
/// (Player.GetButtonDown) is told no when XInput says Select is down and neither Start nor Escape is. Start and Escape still pause.
/// </summary>
internal static class SelectButton
{
    private const int UiCancel = 4;

    private static bool _blocking;

    public static void Block(bool block) => _blocking = block;

    [HarmonyPatch(typeof(Player), nameof(Player.GetButtonDown), typeof(int))]
    private static class ButtonDown
    {
        private static void Postfix(int actionId, ref bool __result)
        {
            if (__result && actionId == UiCancel && _blocking && Gamepad.SelectAlone() && !Input.GetKey(KeyCode.Escape))
            {
                __result = false;
            }
        }
    }
}
