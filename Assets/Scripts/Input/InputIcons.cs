using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

/// <summary>
/// Controller buttons as inline icons in UI Toolkit text: a &lt;sprite&gt; tag naming one of Kenney's Input Prompts
/// (Assets/Data/Images/InputIcons, built into text sprite assets by Tools/Input/Build input icons). A DualShock or
/// DualSense gets PlayStation icons; every other controller Xbox ones.
/// </summary>
public static class InputIcons
{
    public static bool IsPlayStation(Gamepad gamepad) => gamepad is DualShockGamepad;

    /// <summary>The icon tag for a gamepad control path ("&lt;Gamepad&gt;/buttonNorth"), or null when there's none.</summary>
    public static string Glyph(string controlPath, bool playStation)
    {
        string name = IconName(Control(controlPath), playStation);
        return name != null ? $"<sprite name=\"{name}\">" : null;
    }

    /// <summary>The icon tag for a control on this gamepad (Xbox when there is none).</summary>
    public static string Glyph(string controlPath, Gamepad gamepad) => Glyph(controlPath, IsPlayStation(gamepad));

    // "<Gamepad>/buttonSouth" or "<XInputController>/buttonSouth": the part after the device
    static string Control(string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        int slash = path.IndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    static string IconName(string control, bool playStation) => control switch
    {
        "buttonSouth" => playStation ? "playstation_button_color_cross" : "xbox_button_color_a",
        "buttonEast" => playStation ? "playstation_button_color_circle" : "xbox_button_color_b",
        "buttonWest" => playStation ? "playstation_button_color_square" : "xbox_button_color_x",
        "buttonNorth" => playStation ? "playstation_button_color_triangle" : "xbox_button_color_y",
        "leftShoulder" => playStation ? "playstation_trigger_l1" : "xbox_lb",
        "rightShoulder" => playStation ? "playstation_trigger_r1" : "xbox_rb",
        "leftTrigger" => playStation ? "playstation_trigger_l2" : "xbox_lt",
        "rightTrigger" => playStation ? "playstation_trigger_r2" : "xbox_rt",
        "leftStickPress" => playStation ? "playstation_button_l3" : "xbox_ls",
        "rightStickPress" => playStation ? "playstation_button_r3" : "xbox_rs",
        "select" => playStation ? "playstation5_button_create" : "xbox_button_view",
        "start" => playStation ? "playstation5_button_options" : "xbox_button_menu",
        "leftStick" => playStation ? "playstation_stick_l" : "xbox_stick_l",
        "rightStick" => playStation ? "playstation_stick_r" : "xbox_stick_r",
        "dpad" => playStation ? "playstation_dpad" : "xbox_dpad",
        "dpad/up" => playStation ? "playstation_dpad_up" : "xbox_dpad_up",
        "dpad/down" => playStation ? "playstation_dpad_down" : "xbox_dpad_down",
        "dpad/left" => playStation ? "playstation_dpad_left" : "xbox_dpad_left",
        "dpad/right" => playStation ? "playstation_dpad_right" : "xbox_dpad_right",
        _ => null,
    };
}
