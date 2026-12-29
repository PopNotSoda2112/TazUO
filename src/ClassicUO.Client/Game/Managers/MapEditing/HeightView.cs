#nullable enable
using System;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>
/// Which heights the world editor shows. What it hides can't be pointed at either, and the tools for areas leave it alone.
/// Main thread only.
/// </summary>
public sealed class HeightView
{
    /// <summary>From one floor of a building to the next</summary>
    public const int FLOOR = 20;

    // A floor tile may lie a little below the feet on it. The next floor up must stay out.
    private const int BELOW_FEET = 2;

    /// <summary>Raised when anything here has changed</summary>
    public event Action? Changed;

    /// <summary>Whether it hides anything. Off, the game hides roofs over the player as it always does.</summary>
    public bool IsOn { get; private set; }

    /// <summary>One end of the range</summary>
    public int MinZ { get; private set; } = sbyte.MinValue;

    /// <summary>The other end, which may be the lower one while a number is being typed</summary>
    public int MaxZ { get; private set; } = sbyte.MaxValue;

    /// <summary>The height somebody stands at on the lowest floor shown</summary>
    public int FloorZ => Math.Min(Math.Min(MinZ, MaxZ) + BELOW_FEET, Math.Max(MinZ, MaxZ));

    /// <summary>Whether the ground shows at any height</summary>
    public bool ShowsAllGround { get; private set; } = true;

    /// <summary>Another number after every change</summary>
    public int Version { get; private set; }

    /// <summary>Whether an object at some height is shown</summary>
    /// <param name="z">Its height</param>
    /// <returns>Whether it is</returns>
    public bool Includes(int z) => !IsOn || z >= Math.Min(MinZ, MaxZ) && z <= Math.Max(MinZ, MaxZ);

    /// <summary>Whether ground at some height is shown</summary>
    /// <param name="z">Its height</param>
    /// <returns>Whether it is</returns>
    public bool IncludesGround(int z) => ShowsAllGround || Includes(z);

    /// <summary>Turns it on or off, and keeps the range</summary>
    /// <param name="isOn">Which</param>
    public void Turn(bool isOn)
    {
        IsOn = isOn;
        OnChanged();
    }

    /// <summary>Changes the range</summary>
    /// <param name="minZ">One end</param>
    /// <param name="maxZ">The other</param>
    public void SetRange(int minZ, int maxZ)
    {
        MinZ = Math.Clamp(minZ, sbyte.MinValue, sbyte.MaxValue);
        MaxZ = Math.Clamp(maxZ, sbyte.MinValue, sbyte.MaxValue);
        OnChanged();
    }

    /// <summary>Changes whether the ground shows at any height</summary>
    /// <param name="shows">Whether it does</param>
    public void ShowAllGround(bool shows)
    {
        ShowsAllGround = shows;
        OnChanged();
    }

    /// <summary>Shows one floor of a building and nothing above or below it</summary>
    /// <param name="feetZ">The height somebody on that floor stands at</param>
    public void ShowFloor(int feetZ)
    {
        IsOn = true;
        SetRange(feetZ - BELOW_FEET, feetZ - BELOW_FEET + FLOOR - 1);
    }

    /// <summary>Moves the range up or down, as far as the map goes</summary>
    /// <param name="floors">By how many floors, below 0 for down</param>
    public void MoveBy(int floors)
    {
        int step = Math.Clamp(floors * FLOOR, sbyte.MinValue - Math.Min(MinZ, MaxZ), sbyte.MaxValue - Math.Max(MinZ, MaxZ));
        SetRange(MinZ + step, MaxZ + step);
    }

    /// <summary>Goes back to showing everything</summary>
    public void Reset()
    {
        IsOn = false;
        ShowsAllGround = true;
        SetRange(sbyte.MinValue, sbyte.MaxValue);
    }

    private void OnChanged()
    {
        Version++;
        Changed?.Invoke();
    }
}
