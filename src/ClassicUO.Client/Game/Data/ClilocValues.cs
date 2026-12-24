namespace ClassicUO.Game.Data;

/// <summary>
///     Cliloc IDs that carry meaning to the client, for matching against an object's property list
///     (see <see cref="ClassicUO.Game.Managers.ObjectPropertiesListManager"/>). Only IDs the client
///     actually reacts to belong here; the full cliloc table lives in the UO data files.
/// </summary>
/// <remarks>
///     Backed by <see cref="int"/> to match <c>ItemProperty.Clilocs</c>. The wire format is a big-endian
///     uint32, but every ID in use is well inside the positive int range and the packet reader narrows to
///     <see cref="int"/> on arrival.
/// </remarks>
public enum ClilocValues : int
{
    /// <summary>"Locked down" - item is fixed in place inside a house and cannot be picked up.</summary>
    LockedDown = 501643, // 0x7A78B

    /// <summary>"Locked down and secured" - locked down container that only the owner may access.</summary>
    LockedDownAndSecured = 501644, // 0x7A78C

    /// <summary>"[~1_stuff~]", or "~1_stuff~" in Frost and Ember's data - a short note from the server, such as "Kept"</summary>
    BracketedNote = 1049644, // 0x10042C

    /// <summary>"~1_COUNT~ items, ~2_WEIGHT~ stones" - what a container holds, on servers from before Mondain's Legacy.</summary>
    ContentsCount = 1050044, // 0x1005BC

    /// <summary>"Contents: ~1_COUNT~/~2_MAXCOUNT~ items, ~3_WEIGHT~/~4_MAXWEIGHT~ stones" - what a container holds.</summary>
    ContentsWithWeightLimit = 1072241, // 0x105C71

    /// <summary>"Contents: ~1_COUNT~/~2_MAXCOUNT~ items, ~3_WEIGHT~ stones" - what a container with no weight limit holds.</summary>
    Contents = 1073841, // 0x1062B1

    /// <summary>"Ammo: ~1_QUANTITY~/~2_CAPACITY~ arrows" - on a quiver, also when it is empty.</summary>
    QuiverArrows = 1075265, // 0x106841

    /// <summary>"Ammo: ~1_QUANTITY~/~2_CAPACITY~ bolts" - on a quiver.</summary>
    QuiverBolts = 1075266, // 0x106842

    /// <summary>"Bowyer Can Appraise" - the first of Frost and Ember's lines for who can identify an item.</summary>
    AppraiseFirst = 1029760, // 0xFB680

    /// <summary>"Merchant Can Appraise" - the last of those lines.</summary>
    AppraiseLast = 1029776 // 0xFB690
}
