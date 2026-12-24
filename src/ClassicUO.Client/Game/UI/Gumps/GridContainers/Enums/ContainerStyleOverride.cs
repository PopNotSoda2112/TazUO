#nullable enable
namespace ClassicUO.Game.UI.Gumps;

/// <summary>The window the backpack or bank opens in, set apart from the other containers</summary>
public enum ContainerStyleOverride
{
    /// <summary>Follow the <see cref="ClassicUO.Configuration.Profile.ContainerStyle"/> preference.</summary>
    SameAsOthers,

    /// <summary>Always a grid container.</summary>
    Grid,

    /// <summary>Always an original-style container.</summary>
    Original
}
