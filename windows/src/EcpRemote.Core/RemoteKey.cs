namespace EcpRemote.Core;

/// <summary>ECP key names, matching RemoteButton.apiValue in the Apple app.</summary>
public static class RemoteKey
{
    public const string Up = "Up";
    public const string Down = "Down";
    public const string Left = "Left";
    public const string Right = "Right";
    public const string Select = "Select";
    public const string Home = "Home";
    public const string Back = "Back";
    public const string Power = "Power";
    public const string PowerOn = "PowerOn";
    public const string PowerOff = "PowerOff";
    public const string VolumeMute = "VolumeMute";
    public const string VolumeUp = "VolumeUp";
    public const string VolumeDown = "VolumeDown";
    public const string Info = "Info";
    public const string InstantReplay = "InstantReplay";
    public const string Rewind = "Rev";
    public const string FastForward = "Fwd";
    public const string PlayPause = "Play";
    public const string FindRemote = "FindRemote";
    public const string Backspace = "Backspace";
    public const string Search = "Search";
    public const string Enter = "Enter";
    public const string ChannelUp = "ChannelUp";
    public const string ChannelDown = "ChannelDown";
    public const string InputTuner = "InputTuner";
    public const string InputHdmi1 = "InputHDMI1";
    public const string InputHdmi2 = "InputHDMI2";
    public const string InputHdmi3 = "InputHDMI3";
    public const string InputHdmi4 = "InputHDMI4";
    public const string InputAv1 = "InputAV1";

    /// <summary>
    /// ECP types a character with <c>Lit_</c> followed by the URL-encoded character.
    /// </summary>
    public static string Literal(char c) => "Lit_" + Uri.EscapeDataString(c.ToString());

    public static string Literal(string text) => "Lit_" + Uri.EscapeDataString(text);
}
